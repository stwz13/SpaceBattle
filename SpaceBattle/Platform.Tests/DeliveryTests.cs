using Adapters.Execution;
using Platform.Contracts;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    private sealed record CallbackSink(Action<string> Send) : IEventSink
    {
        public void Deliver(string eventId, string name, long version) => Send(eventId);
    }

    [Fact]
    public async Task Outbox_does_not_hold_storage_during_callbacks()
    {
        await using var instance = Start(new FileStore(_directory));
        await Seed(instance);
        var ids = new HashSet<string>();
        var sink = new CallbackSink(id =>
        {
            Assert.True(ids.Add(id));
            Assert.Equal(3, instance.Export("operator").Version);
        });
        instance.Deliver(sink);
        instance.Deliver(sink);
        Assert.Equal(3, ids.Count);
    }

    [Fact]
    public async Task Lost_ownership_during_delivery_preserves_id_for_retry()
    {
        var store = new MemoryStore();
        await using var source = Start(store);
        await using var target = Start(store, Second);
        await Seed(source);
        string? pending = null;
        Assert.Throws<Rejection>(() => source.Deliver(new CallbackSink(id =>
        {
            pending = id;
            target.TakeOver("operator", source.Prepare("operator", Guid.NewGuid(), Second.Node));
        })));
        var delivered = new List<string>();
        target.Deliver(new CallbackSink(delivered.Add));
        Assert.Equal(3, delivered.Count);
        Assert.Equal(pending, delivered[0]);
    }
}
