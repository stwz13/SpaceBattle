using Adapters.Execution;
using Adapters.Http;
using Microsoft.AspNetCore.Http;
using Platform.Contracts;
using System.Security.Claims;
using System.Text;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    private sealed class Endpoint(Func<Request, Reply> respond) : IEndpoint
    {
        public int Calls { get; private set; }

        public Task<Reply> Invoke(string subject, Request request, CancellationToken cancellation = default)
        {
            Calls++;
            return Task.FromResult(respond(request));
        }
    }

    [Theory]
    [InlineData(Permission.View, true)]
    [InlineData(Permission.Execute, true)]
    [InlineData(Permission.Result, true)]
    [InlineData(Permission.Manage, false)]
    [InlineData(Permission.Transfer, false)]
    [InlineData(Permission.Export, false)]
    public void Local_permissions_distinguish_operator_from_caller(Permission permission, bool allowed)
    {
        var access = new LocalAccess();
        Assert.Equal(allowed, access.Allows("alice", permission));
        Assert.True(access.Allows("operator", permission));
        Assert.False(access.Allows("operator", (Permission)99));
    }

    private static async Task<Reply> HttpResponse(Endpoint endpoint, byte[] body, int expected, ClaimsIdentity? identity)
    {
        var context = new DefaultHttpContext { User = new ClaimsPrincipal() };
        if (identity != null) context.User.AddIdentity(identity);
        using var input = new MemoryStream(body);
        using var output = new MemoryStream();
        context.Request.Body = input;
        context.Response.Body = output;
        await new HttpBridge(endpoint).Handle(context);
        Assert.Equal(expected, context.Response.StatusCode);
        var reply = Wire.Read<Reply>(Encoding.UTF8.GetString(output.ToArray()));
        Assert.Equal(reply.Id.ToString(), context.Response.Headers["X-Correlation-ID"].ToString());
        return reply;
    }

    private static ClaimsIdentity User(string name) => new([new Claim(ClaimTypes.Name, name)], "test");

    [Theory]
    [InlineData(null, false, 200)]
    [InlineData(null, true, 202)]
    [InlineData(Failure.Forbidden, false, 403)]
    [InlineData(Failure.Conflict, false, 409)]
    [InlineData(Failure.Overloaded, false, 429)]
    [InlineData(Failure.Internal, false, 500)]
    [InlineData(Failure.InvalidInput, false, 400)]
    [InlineData(Failure.UnknownCommand, false, 400)]
    [InlineData(Failure.Canceled, false, 400)]
    public async Task Http_preserves_result_and_correlation_id(Failure? error, bool pending, int status)
    {
        var request = Pay(1);
        var expected = new Reply(request.Id, 12, Error: error, Pending: pending);
        var endpoint = new Endpoint(_ => expected);
        var bytes = Encoding.UTF8.GetBytes(Wire.Write(request).PadRight(131072));
        Assert.Equal(expected, await HttpResponse(endpoint, bytes, status, User("alice")));
        Assert.Equal(1, endpoint.Calls);
    }

    [Fact]
    public async Task Http_rejects_bad_identity_and_payload_before_dispatch()
    {
        var endpoint = new Endpoint(_ => throw new IOException());
        var bytes = Encoding.UTF8.GetBytes(Wire.Write(Pay(1)));
        foreach (var identity in new[] { null, new ClaimsIdentity(), User(" ") })
            Assert.Equal(Failure.Forbidden, (await HttpResponse(endpoint, bytes, 403, identity)).Error);
        foreach (var body in new byte[][] { [0xff], [], new byte[131073] })
            Assert.Equal(Failure.InvalidInput, (await HttpResponse(endpoint, body, 400, User("alice"))).Error);
        Assert.Equal(0, endpoint.Calls);
        Assert.Equal(Failure.Internal, (await HttpResponse(endpoint, bytes, 500, User("alice"))).Error);
        Assert.Equal(1, endpoint.Calls);
    }

    [Fact]
    public async Task Router_retries_only_with_a_reachable_new_owner()
    {
        var request = Pay(1);
        var lost = new Router(() => First, _ => null);
        Assert.Equal(Failure.Overloaded, (await lost.Invoke("alice", request)).Error);
        var conflict = new Reply(request.Id, 4, Error: Failure.Conflict);
        var node = new Endpoint(_ => conflict);
        var unchanged = new Router(() => First, _ => node);
        Assert.Same(conflict, await unchanged.Invoke("alice", request));
        var owners = new Queue<Owner>([First, Second]);
        var offline = new Router(owners.Dequeue, owner => owner == First ? node : null);
        Assert.Same(conflict, await offline.Invoke("alice", request));
        Assert.Equal(2, node.Calls);
        var healthy = new Endpoint(r => new Reply(r.Id, 5));
        var direct = new Router(() => First, _ => healthy);
        Assert.Equal(5, (await direct.Invoke("alice", request)).Version);
        Assert.Equal(1, healthy.Calls);
    }
}
