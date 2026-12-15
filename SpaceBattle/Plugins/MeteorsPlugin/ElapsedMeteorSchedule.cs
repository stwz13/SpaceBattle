using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal sealed class ElapsedMeteorSchedule : IMeteorSchedule
{
    private readonly IBattleElapsed _clock;
    private readonly long _interval;

    public ElapsedMeteorSchedule(IBattleElapsed clock, int seconds)
    {
        ArgumentNullException.ThrowIfNull(clock);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(seconds);
        _clock = clock;
        _interval = TimeSpan.FromSeconds(seconds).Ticks;
    }

    public long Now => _clock.Elapsed.Ticks;
    public long NextAfter(long current) => checked(current + _interval);
    public MeteorFieldSnapshot Save(long next, long index) => new(TimeSpan.FromTicks(next), index);

    public long ReadNext(MeteorFieldSnapshot snapshot)
    {
        if (snapshot.RoundBased) return NextAfter(Now);
        if (snapshot.NextSpawn is TimeSpan time && time.Ticks >= 0 && snapshot.NextRound is null) return time.Ticks;
        throw new FormatException("Invalid meteor deadline in snapshot.");
    }
}
