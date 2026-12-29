using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    [Fact]
    public void Expired_preparation_is_rejected_even_when_the_timer_has_not_fired()
    {
        var clock = new ElapsedClock();
        var limit = TimeSpan.FromMinutes(1);

        Assert.Throws<OperationCanceledException>(() => new ExecutionDeadline().Run(limit, clock, token =>
        {
            clock.Advance(limit);
            Assert.False(token.IsCancellationRequested);
            return "prepared";
        }));
    }

    [Fact]
    public void Shared_worker_rejects_late_candidates_even_before_the_timer_fires()
    {
        var deadline = new WorkerDeadline();
        var clock = new ElapsedClock();
        Assert.Throws<OperationCanceledException>(() => deadline.Run(TimeSpan.Zero, clock, _ => 0));
        Assert.Throws<OperationCanceledException>(() => deadline.Run(TimeSpan.FromMinutes(1), clock, _ =>
        {
            clock.Advance(TimeSpan.FromMinutes(2));
            return 1;
        }));
        Assert.Equal(2, deadline.Run(Timeout.InfiniteTimeSpan, clock, _ => 2));
    }

    private sealed class ElapsedClock : TimeProvider
    {
        private long _timestamp;

        public override long TimestampFrequency => TimeSpan.TicksPerSecond;
        public override long GetTimestamp() => Interlocked.Read(ref _timestamp);
        public void Advance(TimeSpan elapsed) => Interlocked.Add(ref _timestamp, elapsed.Ticks);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Expired_validation_cannot_publish_or_deliver(bool disk)
    {
        await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Add(new SlowValidation()).Build().StartAsync();
        var validator = Assert.IsType<SlowValidation>(root.Get<IApplication>());
        IJournalStore store = disk ? new FileStore(_directory) : new MemoryStore();
        await using var api = new Instance(root, Key with { Application = "slow" }, "v1", First, store,
            new LocalAccess(), disk, timeout: TimeSpan.FromMilliseconds(500));
        var request = Cmd("add", 1);
        var limit = TimeSpan.FromSeconds(5);
        try
        {
            var call = api.Invoke("user", request);
            await validator.Entered.Task.WaitAsync(limit);
            var reply = await call.WaitAsync(limit);
            Assert.Equal(Failure.Canceled, reply.Error);
            Assert.Equal(reply, await api.Invoke("user", request));
        }
        finally { validator.Release.TrySetResult(); }
        await validator.Finished.Task.WaitAsync(limit);
        api.Recover();
        var journal = api.Export("operator");
        Assert.True(journal.Quarantined);
        Assert.Equal(0, journal.Version);
        Assert.Equal("[]", journal.State);
        Assert.Equal(Failure.Canceled, Assert.Single(journal.Entries).Result!.Error);
        api.Deliver(this);
        Assert.Empty(_events);
        api.ValidateSnapshot("operator", journal);
    }
}
