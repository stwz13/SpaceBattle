using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using SpaceBattle.Http;
using SpaceBattle.Lib;
using System.Text.Json.Nodes;
using System.Net;
using System.Net.Http.Headers;

namespace SpaceBattle.Tests;

public partial class PeerTransferHttpTests
{
    [Fact]
    public async Task Original_address_waits_for_commit_then_forwards_authenticated_reads()
    {
        await using var target = new Host("other", configure: services =>
            services.AddSingleton<IHttpGameProjectionFallback, FuelProjection>());
        var waiting = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var token = AuthenticationTests.Token("p", "demo");
        await using var source = new Host("demo", () => new PeerHandler(target.Server.CreateHandler(),
            async (request, response) =>
            {
                if (response.StatusCode == HttpStatusCode.Created)
                {
                    waiting.TrySetResult();
                    await release.Task.WaitAsync(Timeout);
                }
                if (request.Method != HttpMethod.Get || request.RequestUri!.AbsolutePath != "/games/demo/state")
                    return response;
                Assert.Equal(token, request.Headers.Authorization?.Parameter);
                Assert.Equal("?after=3", request.RequestUri.Query);
                Assert.False(request.Headers.Contains("Cookie"));
                return response;
            }));
        using var client = source.CreateClient();
        await CreateShip(client, "live", 17);
        var original = Assert.IsAssignableFrom<IManagedGameHost>(source.Runtime.Find("demo"));
        await original.Enqueue(() => Assert.Equal(17, Fuel("live"))).WaitAsync(Timeout);
        var transfer = StartTransfer(client);
        await waiting.Task.WaitAsync(Timeout);
        using var read = new HttpRequestMessage(HttpMethod.Get, "/games/demo/state?after=3");
        read.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        read.Headers.Add("Cookie", "local=only");
        var result = client.SendAsync(read);
        try { Assert.False(result.IsCompleted); }
        finally { release.TrySetResult(); }
        using var moved = await transfer.WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.NoContent, moved.StatusCode);
        using var reply = await result.WaitAsync(Timeout);
        Assert.Equal(HttpStatusCode.OK, reply.StatusCode);
        Assert.Equal("17", await reply.Content.ReadAsStringAsync());
        using var loop = new HttpRequestMessage(HttpMethod.Get, "/games/demo/state");
        loop.Headers.Add("X-Game-Transfer-Hops", "8");
        using var rejected = await client.SendAsync(loop);
        Assert.Equal(HttpStatusCode.LoopDetected, rejected.StatusCode);
        using var unauthorized = await client.GetAsync("/games/demo/result");
        Assert.Equal(HttpStatusCode.Unauthorized, unauthorized.StatusCode);
    }

    private sealed class FuelProjection(IServerApplication server) : IHttpGameProjectionFallback
    {
        public async Task<IResult?> Read(GamePluginService<Func<PlayerIdentity, JsonObject?>> projection,
            PlayerIdentity player, CancellationToken cancellationToken)
        {
            var game = Assert.IsAssignableFrom<IManagedGameHost>(server.Runtime.Find(player.GameId));
            object? fuel = null;
            await game.Execute(() => fuel = Fuel("live")).WaitAsync(cancellationToken);
            return Results.Ok(fuel);
        }
    }
}
