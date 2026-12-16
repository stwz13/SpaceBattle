namespace SpaceBattle.Plugins.BattlePlayback;

public sealed class BattleEventMetrics : IBattleObserver
{
    private long _ticks;
    private long _finishes;

    public long ObservedTicks => Interlocked.Read(ref _ticks);
    public long ObservedFinishes => Interlocked.Read(ref _finishes);

    public Task Observe(BattleEvent value, CancellationToken cancellationToken)
    {
        if (value.Finished) Interlocked.Increment(ref _finishes);
        else Interlocked.Increment(ref _ticks);
        return Task.CompletedTask;
    }
}
