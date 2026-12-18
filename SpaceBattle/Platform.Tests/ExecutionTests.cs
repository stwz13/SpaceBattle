using Adapters.Execution;
using Adapters.Extensions;
using Adapters.Http;
using Applications.Ledger;
using Applications.Tickets;
using Microsoft.AspNetCore.Http;
using Platform.Contracts;
using Platform.Runtime;
using System.Security.Claims;
using System.Text;

namespace Platform.Tests;

public sealed partial class ExecutionTests : IDisposable, IMeasurements, IAccess, IEventSink
{
    private static readonly Address Key = new("ledger", "team", "one");
    private static readonly Owner First = new("first", 1);
    private static readonly Owner Second = new("second", 2);
    private readonly string _directory = Directory.CreateTempSubdirectory().FullName;
    private readonly ProfileScope _root = new ProfileBuilder().Add(new ExecutionModule()).Add(new LedgerModule()).Build().Start();
    private readonly HashSet<string> _events = [];
    private bool _revoked;
    public bool Allows(string user, Permission permission) => !_revoked || user == "operator";
    void IMeasurements.Record(string metric, double value) => throw new InvalidOperationException();
    void IEventSink.Deliver(string eventId, string name, long version)
    {
        if (_events.Add(eventId) && version == 1) throw new IOException();
    }
    private Instance Start(IJournalStore store, Owner? owner = null, IAccess? access = null) =>
        new(_root, Key, "v1", owner ?? First, store, access ?? new LocalAccess(), store.Durable);
    private static Request Cmd(string name, object args) => new(Guid.NewGuid(), name, Wire.Write(args));
    private static Request Pay(long amount) => Cmd("Transfer", new Transfer("A", "B", "RUB", amount));
    private static async Task Seed(IEndpoint api)
    {
        Assert.Null((await api.Invoke("admin", Cmd("OpenAccount", new Open("A", "RUB", "alice")))).Error);
        Assert.Null((await api.Invoke("admin", Cmd("OpenAccount", new Open("B", "RUB", "bob")))).Error);
        Assert.Equal(3, (await api.Invoke("cashier", Cmd("FundAccount", new Fund("A", "RUB", 10000)))).Version);
    }
    private static async Task Balances(IEndpoint api, long a, long b)
    {
        Assert.Equal(a.ToString(), (await api.Invoke("alice", Cmd("GetBalance", new Account("A")))).Value);
        Assert.Equal(b.ToString(), (await api.Invoke("bob", Cmd("GetBalance", new Account("B")))).Value);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Exactly_one_pair_per_id_across_contention_and_restart(bool disk)
    {
        IJournalStore store = disk ? new FileStore(_directory) : new MemoryStore();
        await using var api = Start(store);
        await Seed(api);
        var pay = Pay(2500);
        var outcomes = await Task.WhenAll(Enumerable.Range(0, 100).Select(_ => api.Invoke("alice", pay)));
        Assert.Single(outcomes.Distinct());
        Assert.Equal(4, outcomes[0].Version);
        await Balances(api, 7500, 2500);
        Assert.Equal(Failure.Conflict, (await api.Invoke("alice", Pay(2501) with { Id = pay.Id })).Error);
        Assert.Equal(Failure.Forbidden, (await api.Invoke("bob", pay)).Error);
        var lookup = new Request(pay.Id, "GetOperation", "{}");
        Assert.Equal(Failure.Forbidden, (await api.Invoke("bob", lookup)).Error);
        Assert.Equal(outcomes[0], await api.Invoke("alice", lookup));
        var results = await Task.WhenAll(api.Invoke("alice", Pay(6000)), api.Invoke("alice", Pay(6000)));
        var failed = Assert.Single(results, r => r.Error != null);
        Assert.Equal(failed, await api.Invoke("alice", Pay(6000) with { Id = failed.Id }));
        await using var restarted = Start(disk ? new FileStore(_directory) : store);
        await Balances(restarted, 1500, 8500);
        Assert.Equal(outcomes[0], await restarted.Invoke("alice", pay));
        var book = Wire.Read<Book>(restarted.Export("operator").State);
        Assert.Equal(6, book.Journal.Count);
        Assert.All(book.Journal.Chunk(2), pair => Assert.Equal(0, pair.Sum(e => e.Amount)));
        Assert.Equal(3, Wire.Read<Entry[]>((await api.Invoke("alice", Cmd("Statement", new Account("A")))).Value!).Length);
        Assert.Equal(Failure.Forbidden, (await api.Invoke("bob", Cmd("Statement", new Account("A")))).Error);
        Assert.Throws<IOException>(() => api.Deliver(this));
        restarted.Deliver(this);
        Assert.Equal(5, _events.Count);
    }

    [Fact]
    public async Task Failure_after_debit_does_not_change_either_side()
    {
        Assert.Throws<InvalidOperationException>(() => new Instance(_root, Key, "v1", First, new MemoryStore(), new LocalAccess()));
        await using var api = new Instance(_root, Key, "v1", First, new MemoryStore(), new LocalAccess(), false, metrics: this);
        await Seed(api);
        foreach (var request in new[] { Pay(0), Pay(-1), Pay(10001), Pay(1) with { Expected = 2 }, Pay(1) with { Schema = 2 },
            Pay(1) with { Arguments = "{}" }, Pay(1) with { Arguments = new string('x', 65537) },
            Cmd("Transfer", new Transfer("A", "A", "RUB", 1)), Cmd("Transfer", new Transfer("A", "B", "EUR", 1)) })
            Assert.NotNull((await api.Invoke("alice", request)).Error);
        Assert.Equal(Failure.Forbidden, (await api.Invoke("bob", Pay(1))).Error);
        var pay = Pay(50);
        await api.Invoke("alice", pay);
        var reverse = Cmd("ReverseTransfer", new Reverse(pay.Id));
        Assert.Null((await api.Invoke("auditor", reverse)).Error);
        Assert.NotNull((await api.Invoke("auditor", reverse with { Id = Guid.NewGuid() })).Error);
        await Balances(api, 10000, 0);
        Assert.Null((await api.Invoke("admin", Cmd("CloseAccount", new Account("B")))).Error);
        Assert.NotNull((await api.Invoke("alice", Pay(1))).Error);
        Assert.Null((await api.Invoke("cashier", Cmd("FundAccount", new Fund("A", "RUB", long.MaxValue - 10000)))).Error);
        var before = api.Export("operator");
        Assert.Equal(Failure.InvalidInput, (await api.Invoke("cashier", Cmd("FundAccount", new Fund("A", "RUB", 1)))).Error);
        Assert.Equal(before.State, api.Export("operator").State);
        api.Restore("operator", before);
        Assert.Throws<Rejection>(() => api.Export("alice"));
        Assert.Equal(Failure.Canceled, (await api.Invoke("alice", Pay(1), new CancellationToken(true))).Error);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Snapshot_tail_and_handoff_fence_previous_owner(bool xml)
    {
        var store = new FileStore(_directory);
        await using var source = Start(store);
        await using var target = Start(new FileStore(_directory), Second);
        await Seed(source);
        var path = Path.Combine(_directory, "snapshot");
        ICheckpointCodec codec = xml ? new XmlCheckpoint() : new JsonCheckpoint();
        var snapshots = new ModuleSnapshots(_root.Get<IApplication>());
        var legacy = Path.Combine(_directory, "legacy");
        Checkpoints.Save(legacy, source.Export("operator"), codec);
        var original = Checkpoints.Read(legacy, codec);
        source.ValidateSnapshot("operator", original);
        snapshots.Save(path, original, codec);
        snapshots.Save(path, source.Export("operator"), codec);
        var snapshot = snapshots.Read(path, codec);
        var image = System.Text.Json.Nodes.JsonNode.Parse(codec.Decode(File.ReadAllBytes(path)))!;
        var last = image["Image"]!["Sections"]![1]!;
        Assert.Equal("postings", last["Name"]!.GetValue<string>());
        last["Schema"] = 99;
        image["Checksum"] = Wire.Hash(image["Image"]!);
        var incompatible = Path.Combine(_directory, "unsupported");
        File.WriteAllBytes(incompatible, codec.Encode(Encoding.UTF8.GetBytes(image.ToJsonString())));
        Assert.Throws<InvalidDataException>(() => snapshots.Read(incompatible, codec));
        Assert.Equal(snapshot.State, source.Export("operator").State);
        await using var restored = Start(new MemoryStore());
        restored.Restore("operator", snapshot);
        var transfer = Pay(2500);
        Assert.Equal(await source.Invoke("alice", transfer), await restored.Invoke("alice", transfer));
        source.Restore("operator", snapshot);
        await Balances(source, 7500, 2500);
        File.WriteAllText(path, File.ReadAllText(path)[..^3]);
        Assert.ThrowsAny<Exception>(() => snapshots.Read(path, codec));
        Assert.Equal(snapshot.State, snapshots.Read(path + ".previous", codec).State);
        snapshot.State = "{}";
        Assert.Throws<InvalidDataException>(() => source.Restore("operator", snapshot));
        var canceled = source.Prepare("operator", Guid.NewGuid(), "second");
        source.Cancel("operator", canceled.Id);
        Assert.Throws<Rejection>(() => target.TakeOver("operator", canceled));
        var move = source.Prepare("operator", Guid.NewGuid(), "second");
        Assert.Equal(move, source.Prepare("operator", move.Id, "second"));
        var pending = Pay(100);
        Assert.True((await source.Invoke("alice", pending)).Pending);
        Assert.Throws<Rejection>(() => target.TakeOver("operator", move with { Digest = "bad" }));
        target.TakeOver("operator", move);
        target.TakeOver("operator", move);
        Assert.Throws<Rejection>(() => source.Cancel("operator", move.Id));
        Assert.Equal(Failure.Conflict, (await source.Invoke("alice", Pay(1))).Error);
        Assert.Equal(4, (await target.Invoke("alice", transfer)).Version);
        var route = new Queue<Owner>([First, Second]);
        var router = new Router(route.Dequeue, owner => owner == First ? source : target);
        Assert.Equal(5, (await router.Invoke("alice", pending)).Version);
        await Balances(target, 7400, 2600);
    }

    [Fact]
    public async Task Http_and_local_share_policy_and_reject_spoofed_identity()
    {
        await using var api = Start(new MemoryStore(), access: this);
        await Seed(api);
        var bridge = new HttpBridge(api);
        async Task<Reply> Send(string user, string body, int expected)
        {
            var context = new DefaultHttpContext();
            context.User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, user)], "test"));
            context.Request.Body = new MemoryStream(Encoding.UTF8.GetBytes(body));
            using var output = new MemoryStream();
            context.Response.Body = output;
            await bridge.Handle(context);
            Assert.Equal(expected, context.Response.StatusCode);
            return Wire.Read<Reply>(Encoding.UTF8.GetString(output.ToArray()));
        }
        var request = Pay(100);
        var reply = await Send("alice", Wire.Write(request), 200);
        Assert.Equal(reply, await api.Invoke("alice", request));
        await Send("bob", Wire.Write(request)[..^1] + ",\"Subject\":\"alice\"}", 400);
        await Send("bob", Wire.Write(request), 403);
        await Send("alice", Wire.Write(Pay(1) with { Id = request.Id }), 409);
        await Send("alice", new string('x', 140000), 400);
        _revoked = true;
        await Send("alice", Wire.Write(request), 403);
        Assert.Equal(4, api.Export("operator").Version);
    }

    [Fact]
    public async Task External_modules_isolate_roles_and_wake_once()
    {
        using var root = new ProfileBuilder().Add(new ExecutionModule()).Add(new TicketsModule()).Add(new AccessModule())
            .Add(new MetricsModule()).Add(new XmlModule()).Build().Start();
        Assert.IsType<XmlCheckpoint>(root.Get<ICheckpointCodec>());
        var memory = new MemoryStore();
        var starts = 0;
        Instance Create()
        {
            starts++;
            return new Instance(root, Key with { Application = "tickets" }, "v1", First, memory,
                root.Get<IAccess>(), false, metrics: root.Get<IMeasurements>());
        }
        await using var api = new Resident(Create, TimeProvider.System);
        var ticket = new SelectTicket("A");
        var create = Cmd("Create", ticket);
        Assert.Equal(Failure.Forbidden, (await api.Invoke("guest", create)).Error);
        Assert.Null((await api.Invoke("alice", create)).Error);
        await api.Evict(TimeSpan.Zero);
        var replies = await Task.WhenAll(Enumerable.Range(0, 50).Select(_ => api.Invoke("alice", create)));
        Assert.Equal(2, starts);
        Assert.All(replies, reply => Assert.Equal(1, reply.Version));
        Assert.Null((await api.Invoke("bob", Cmd("Assign", ticket))).Error);
        Assert.Equal(Failure.Forbidden, (await api.Invoke("eve", Cmd("Assign", ticket))).Error);
        Assert.Equal("[]", (await api.Invoke("eve", Cmd("List", new ListTickets()))).Value);
        Assert.Null((await api.Invoke("bob", Cmd("Close", ticket))).Error);
        await using var again = Create();
        again.Restore("operator", again.Export("operator"));
    }
    public void Dispose()
    {
        _root.Dispose();
        Directory.Delete(_directory, true);
    }
}
