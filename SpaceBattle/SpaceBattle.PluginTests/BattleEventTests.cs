using Microsoft.Extensions.Logging.Abstractions;
using SpaceBattle.Lib;
using SpaceBattle.Plugins.BattlePlayback;

namespace SpaceBattle.PluginTests;

public sealed class BattleEventTests
{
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
}
