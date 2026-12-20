using Adapters.Execution;
using Adapters.Http;
using Microsoft.AspNetCore.Http;
using Platform.Contracts;
using System.Security.Claims;
using System.Text;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Paused_delivery_keeps_the_same_event_until_acknowledged(bool transfer)
    {
        var store = new MemoryStore();
        await using var api = Start(store);
        var ids = new List<string>();
        var collect = new CallbackSink(ids.Add);
        api.Deliver(collect);
        await Seed(api);
        var id = Guid.NewGuid();
        void Pause(string key)
        {
            ids.Add(key);
            if (transfer) api.Prepare("operator", id, Second.Node);
            else store.Transact<bool>(Key, journal =>
            {
                var failed = Pay(1);
                journal!.Entries.Add(new Message("alice", failed, Wire.Hash(failed),
                    new Reply(failed.Id, journal.Version, Error: Failure.Canceled)));
                journal.Quarantined = true;
                return (true, journal);
            });
        }
        api.Deliver(new CallbackSink(Pause));
        api.Deliver(collect);
        Assert.Single(ids);
        var saved = api.Export("operator");
        Assert.All(saved.Entries, entry => Assert.False(entry.Delivered));
        if (transfer) api.Cancel("operator", id);
        else api.Resume("operator", saved.Entries.Last().Request.Id);
        api.Deliver(collect);
        Assert.Equal(4, ids.Count);
        Assert.Equal(ids[0], ids[1]);
        Assert.Equal(3, ids.Distinct().Count());
    }

    [Fact]
    public async Task Concurrent_acknowledgment_does_not_repeat_completed_events()
    {
        await using var api = Start(new MemoryStore());
        await Seed(api);
        var delivered = new List<string>();
        var initial = new List<string>();
        api.Deliver(new CallbackSink(key =>
        {
            initial.Add(key);
            api.Deliver(new CallbackSink(delivered.Add));
        }));
        Assert.Equal(Assert.Single(initial), delivered.First());
        Assert.Equal(3, delivered.Count);
        Assert.All(api.Export("operator").Entries, entry => Assert.True(entry.Delivered));
    }

    [Fact]
    public async Task Registry_refuses_stale_or_inconsistent_replacements()
    {
        var store = new FileStore(_directory);
        var bridge = new RegistryBridge(store);
        await using var api = Start(store);
        await Seed(api);
        Journal Current() => api.Export("operator");
        var revision = Wire.Hash(Current());

        async Task Conflict(Journal proposed, string? expected = null)
        {
            var call = new RegistryCall(Key, expected ?? revision, proposed);
            var context = new DefaultHttpContext
            {
                User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Role, "node")], "test"))
            };
            using var input = new MemoryStream(Encoding.UTF8.GetBytes(Wire.Write(call)));
            context.Request.Body = input;
            await bridge.Handle(context);
            Assert.Equal(409, context.Response.StatusCode);
            Assert.Equal(revision, Wire.Hash(Current()));
        }

        await Conflict(Current(), "stale");
        var next = Current();
        next.Version--;
        await Conflict(next);
        next = Current();
        next.Entries.RemoveAt(0);
        await Conflict(next);
        next = Current();
        next.Owner = Second;
        await Conflict(next);
        await Conflict(new Journal { Address = Key, Package = "other", State = next.State, Owner = First });
        await Conflict(new Journal { Address = Key with { Instance = "other" }, Package = "v1", State = next.State, Owner = First });

        var move = api.Prepare("operator", Guid.NewGuid(), Second.Node);
        revision = Wire.Hash(Current());
        next = Current();
        next.Owner = new Owner(Second.Node, 10);
        await Conflict(next);
        next.Owner = Second;
        await Conflict(next);
        next.Preparing = null;
        await Conflict(next);
        next.Decisions.Add(move.Id, move);
        next.State = "{}";
        await Conflict(next);
        next.State = Current().State;
        next.Version++;
        await Conflict(next);
    }
}
