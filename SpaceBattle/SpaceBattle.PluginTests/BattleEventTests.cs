using Microsoft.Extensions.Logging.Abstractions;
using SpaceBattle.Lib;
using SpaceBattle.Plugins.BattlePlayback;

namespace SpaceBattle.PluginTests;

public sealed class BattleEventTests
{
    [Fact]
    public async Task Tick_before_the_first_outcome_is_recorded_as_unfinished()
    {
        Assert.Throws<ArgumentNullException>(() => new BattleEventsPlugin(null!));
        await using var stream = new BattleEventStream([], NullLogger<BattleEventStream>.Instance);
        var cursor = new BattleEventCursor("demo", new EventClock { Tick = 1 }, () => null, stream);
        cursor.OnCommittedTick();
        var state = cursor.Save();
        Assert.Equal(1L, state["tick"]!.GetValue<long>());
        Assert.False(state["finished"]!.GetValue<bool>());
    }

    [Fact]
    public async Task Restore_Deduplicates_The_Tick_But_Preserves_The_Final_Event()
    {
        var events = new List<BattleEvent>();
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        await using var stream = new BattleEventStream([
            new RecordingObserver((_, token) => Task.Delay(Timeout.Infinite, token)),
            new RecordingObserver((_, _) => throw new InvalidOperationException()),
            new RecordingObserver((value, _) =>
            {
                events.Add(value);
                if (value.Finished) done.TrySetResult();
                return Task.CompletedTask;
            })], NullLogger<BattleEventStream>.Instance);
        var clock = new EventClock { Tick = 3 };
        var finished = false;
        BattleEventCursor Open() => new("demo", clock, () => new BattleOutcome(true, finished, null), stream);
        var cursor = Open();
        cursor.OnCommittedTick();
        var restored = Open();
        Assert.Throws<FormatException>(() => restored.Restore(new System.Text.Json.Nodes.JsonObject()));
        restored.Restore(cursor.Save());
        restored.OnCommittedTick();
        clock.Tick++;
        restored.OnCommittedTick();
        finished = true;
        restored.OnCommittedTick();
        restored.OnCommittedTick();
        await done.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal([(3L, 0), (4L, 0), (4L, 1)], events.Select(e => (e.Tick, e.Sequence)));
    }

    [Fact]
    public async Task A_Hung_Observer_Cannot_Block_Other_Observers_Or_Shutdown()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var arrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var stream = new BattleEventStream([
            new RecordingObserver((_, _) =>
            {
                entered.TrySetResult();
                return release.Task;
            }),
            new RecordingObserver((value, _) =>
            {
                if (value.Finished) arrived.TrySetResult();
                return Task.CompletedTask;
            })], NullLogger<BattleEventStream>.Instance);
        var timeout = TimeSpan.FromSeconds(5);
        try
        {
            stream.Publish(new BattleEvent("demo", 0, 0, false));
            await entered.Task.WaitAsync(timeout);
            foreach (var tick in Enumerable.Range(1, 300))
                stream.Publish(new BattleEvent("demo", tick, 0, false));
            stream.Publish(new BattleEvent("demo", 300, 1, true));
            await arrived.Task.WaitAsync(timeout);
            Assert.True(stream.Dropped >= 45);
            await stream.DisposeAsync().AsTask().WaitAsync(timeout);
        }
        finally { release.TrySetResult(); }
    }

    [Fact]
    public async Task Shutdown_Is_Bounded_When_A_Synchronous_Observer_Ignores_Cancellation()
    {
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var returned = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var gate = new ManualResetEvent(false);
        var stream = new BattleEventStream([
            new RecordingObserver((_, _) =>
            {
                entered.TrySetResult();
                gate.WaitOne(TimeSpan.FromSeconds(15));
                returned.TrySetResult();
                return Task.CompletedTask;
            })], NullLogger<BattleEventStream>.Instance);
        var timeout = TimeSpan.FromSeconds(5);
        try
        {
            stream.Publish(new BattleEvent("demo", 0, 0, false));
            await entered.Task.WaitAsync(timeout);
            await stream.DisposeAsync().AsTask().WaitAsync(timeout);
            Assert.False(returned.Task.IsCompleted);
        }
        finally
        {
            gate.Set();
            await returned.Task.WaitAsync(timeout);
        }
    }
}
