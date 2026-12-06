namespace SpaceBattle.Lib;

internal sealed class BattleClock(TimeProvider clock, TimeSpan elapsed) : IBattleElapsed
{
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));
    private TimeSpan _elapsed = elapsed;
    private long? _startedAt;

    public TimeSpan Elapsed => _startedAt is long start ? _elapsed + _clock.GetElapsedTime(start) : _elapsed;

    public void Start() => _startedAt ??= _clock.GetTimestamp();

    public void Restore(TimeSpan elapsed) => _elapsed = elapsed;

    public void Pause()
    {
        _elapsed = Elapsed;
        _startedAt = null;
    }
}
