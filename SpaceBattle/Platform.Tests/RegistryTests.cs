using Adapters.Execution;
using Adapters.Http;
using Microsoft.AspNetCore.Http;
using Platform.Contracts;
using System.Net;
using System.Security.Claims;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    private sealed class Link(RegistryBridge service) : HttpMessageHandler
    {
        public bool Offline;
        public bool Authorized = true;
        public bool LostCommit;
        public bool Conflict;
        public bool RejectNextSave;
        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (Offline) throw new HttpRequestException();
            if (RejectNextSave && Wire.Read<RegistryCall>(request.Content!.ReadAsStringAsync().Result).Proposed != null)
            {
                RejectNextSave = false;
                return new HttpResponseMessage(HttpStatusCode.Conflict);
            }
            var context = new DefaultHttpContext();
            if (Authorized) context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "node")], "node"));
            context.Request.Body = request.Content!.ReadAsStream();
            using var output = new MemoryStream();
            context.Response.Body = output;
            service.Handle(context).GetAwaiter().GetResult();
            if (LostCommit && output.Length > 0 && Wire.Read<RegistryRead>(System.Text.Encoding.UTF8.GetString(output.ToArray())) is { Current: null, Revision: not "empty" })
            {
                LostCommit = false;
                throw new HttpRequestException();
            }
            var status = Conflict ? 409 : context.Response.StatusCode;
            Conflict = false;
            return new HttpResponseMessage((HttpStatusCode)status) { Content = new ByteArrayContent(output.ToArray()) };
        }
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Task.FromResult(Send(request, token));
    }

    [Fact]
    public async Task Remote_ownership_survives_lost_ack_and_partition()
    {
        var link = new Link(new RegistryBridge(new FileStore(_directory)));
        using var client = new HttpClient(link) { BaseAddress = new Uri("https://registry.test") };
        var store = new RemoteStore(client);
        await using var a = Start(store);
        await using var b = Start(store, Second);
        link.Authorized = false;
        Assert.Throws<IOException>(() => a.Recover());
        link.Authorized = true;
        link.LostCommit = true;
        await Seed(a);
        var pay = Pay(2500);
        link.Conflict = true;
        Assert.Null((await a.Invoke("alice", pay)).Error);
        var moveId = Guid.NewGuid();
        link.LostCommit = true;
        Assert.Throws<IOException>(() => a.Prepare("operator", moveId, "second"));
        Assert.Throws<Rejection>(() => b.ResumeTransfer("alice", moveId));
        Assert.Throws<Rejection>(() => b.ResumeTransfer("operator", Guid.NewGuid()));
        link.Offline = true;
        Assert.Throws<IOException>(() => b.ResumeTransfer("operator", moveId));
        link.Offline = false;
        link.LostCommit = true;
        Assert.Throws<IOException>(() => b.ResumeTransfer("operator", moveId));
        b.ResumeTransfer("operator", moveId);
        Assert.Equal(Failure.Conflict, (await a.Invoke("alice", Pay(1))).Error);
        await Balances(b, 7500, 2500);
        var inbox = new EventInbox(Path.Combine(_directory, "events"));
        link.LostCommit = true;
        Assert.Throws<IOException>(() => b.Deliver(inbox));
        b.Deliver(inbox);
        inbox.Deliver("sample", "test", 1);
        inbox.Deliver("sample", "test", 1);
        Assert.Throws<InvalidDataException>(() => inbox.Deliver("sample", "different", 1));
        Assert.All(b.Export("operator").Entries, m => Assert.True(m.Delivered));
    }

    [Fact]
    public async Task Timed_out_handler_is_quarantined_until_reviewed()
    {
        var store = new MemoryStore();
        await using var api = new Instance(_root, Key, "v1", First, store, new LocalAccess(), false, timeout: TimeSpan.Zero);
        var request = Cmd("OpenAccount", new Applications.Ledger.Open("A", "RUB", "alice"));
        Assert.Equal(Failure.Canceled, (await api.Invoke("admin", request)).Error);
        Assert.Equal(Failure.Overloaded, (await api.Invoke("admin", request with { Id = Guid.NewGuid() })).Error);
        Assert.Throws<Rejection>(() => api.Resume("operator", Guid.NewGuid()));
        api.Resume("operator", request.Id);
        await using var restarted = Start(store);
        await Seed(restarted);
    }
}
