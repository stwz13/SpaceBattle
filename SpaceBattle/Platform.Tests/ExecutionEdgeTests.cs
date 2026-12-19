using Adapters.Execution;
using Adapters.Http;
using Microsoft.AspNetCore.Http;
using Platform.Contracts;
using Platform.Runtime;
using System.Security.Claims;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    private sealed class DisappearingStore : IJournalStore
    {
        private readonly MemoryStore _inner = new();
        public bool Missing { get; set; }
        public bool Durable => false;
        public T Transact<T>(Address address, Func<Journal?, (T Result, Journal? Save)> action) =>
            Missing ? action(null).Result : _inner.Transact(address, action);
    }

    [Theory]
    [InlineData("journal")]
    [InlineData("entry")]
    [InlineData("content")]
    public async Task Outbox_rejects_replaced_or_missing_event_during_delivery(string change)
    {
        var store = new DisappearingStore();
        await using var api = Start(store);
        await Seed(api);
        var sink = new CallbackSink(_ =>
        {
            store.Transact<bool>(Key, journal =>
            {
                var entries = journal!.Entries;
                if (change == "entry") entries.RemoveAt(0);
                if (change == "content") entries[0] = entries[0] with { Subject = "changed" };
                return (true, journal);
            });
            store.Missing = change == "journal";
        });
        Assert.Equal(Failure.Conflict, Assert.Throws<Rejection>(() => api.Deliver(sink)).Reason);
        store.Missing = false;
        Assert.All(api.Export("operator").Entries, entry => Assert.False(entry.Delivered));
    }

    [Fact]
    public async Task Pending_snapshot_can_be_restored_after_completion_without_redelivery_of_failures()
    {
        var store = new MemoryStore();
        await using var api = Start(store);
        Assert.Equal(Failure.Forbidden, (await api.Invoke("alice", Cmd("GetOperation", new { }))).Error);
        await Seed(api);
        Assert.Throws<Rejection>(() => api.ResumeTransfer("operator", Guid.NewGuid()));
        var request = Pay(1);
        store.Transact<bool>(Key, journal =>
        {
            journal!.Entries.Add(new Message("alice", request, Wire.Hash(request)));
            return (true, journal);
        });
        var snapshot = api.Export("operator");
        var events = new List<string>();
        api.Deliver(new CallbackSink(events.Add));
        Assert.Equal(3, events.Count);
        api.Recover();
        api.Restore("operator", snapshot);
        await Balances(api, 9999, 1);
        Assert.NotNull((await api.Invoke("alice", Pay(20000))).Error);
        api.Deliver(new CallbackSink(events.Add));
        Assert.Equal(4, events.Count);
    }

    [Fact]
    public async Task Registry_limits_contention_and_rejects_anonymous_requests()
    {
        var bridge = new RegistryBridge(new FileStore(_directory));
        var context = new DefaultHttpContext { User = new ClaimsPrincipal() };
        await bridge.Handle(context);
        Assert.Equal(403, context.Response.StatusCode);
        var link = new Link(bridge);
        using var client = new HttpClient(link) { BaseAddress = new Uri("https://registry.test") };
        var store = new RemoteStore(client);
        await using var api = Start(new MemoryStore());
        await Seed(api);
        var proposed = api.Export("operator");
        var attempts = 0;
        Assert.Throws<IOException>(() => store.Transact<bool>(Key, current =>
        {
            Assert.Null(current);
            attempts++;
            link.RejectNextSave = true;
            return (true, proposed);
        }));
        Assert.Equal(8, attempts);
    }

    [Fact]
    public async Task Checkpoint_rejects_oversized_file_and_incomplete_round_trip()
    {
        var path = Path.Combine(_directory, "large");
        using (var stream = File.Create(path)) stream.SetLength(64L * 1024 * 1024 + 1);
        Assert.Throws<InvalidDataException>(() => Checkpoints.Read(path, new JsonCheckpoint()));
        await using var api = Start(new MemoryStore());
        await Seed(api);
        var journal = api.Export("operator");
        journal.State += " ";
        var snapshots = new ModuleSnapshots(_root.Get<IApplication>());
        Assert.Throws<InvalidDataException>(() => snapshots.Save(path, journal, new JsonCheckpoint()));
        Assert.Equal(64L * 1024 * 1024 + 1, new FileInfo(path).Length);
    }

    [Fact]
    public async Task Unused_resident_can_be_disposed_twice_without_creating_an_instance()
    {
        var resident = new Resident(() => throw new InvalidOperationException(), TimeProvider.System);
        await resident.DisposeAsync();
        await resident.DisposeAsync();
    }
}
