using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal sealed class RoundMeteorSchedule : IMeteorSchedule
{
    private readonly IBattleRounds _rounds;
    private readonly int _interval;

    public RoundMeteorSchedule(IBattleRounds rounds, int interval)
    {
        ArgumentNullException.ThrowIfNull(rounds);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(interval);
        _rounds = rounds;
        _interval = interval;
    }

    public long Now => _rounds.Number;
    public long NextAfter(long current) => checked(current + _interval);
    public MeteorFieldSnapshot Save(long next, long index) => new(null, index, true, next);

    public long ReadNext(MeteorFieldSnapshot snapshot)
    {
        if (!snapshot.RoundBased) return NextAfter(Now);
        if (snapshot.NextRound is long next && next >= 0 && snapshot.NextSpawn is null) return next;
        // The previous format stored one whole second per round.
        if (snapshot.NextRound is null && snapshot.NextSpawn is TimeSpan legacy &&
            legacy.Ticks >= 0 && legacy.Ticks % TimeSpan.TicksPerSecond == 0)
            return legacy.Ticks / TimeSpan.TicksPerSecond;
        throw new FormatException("Invalid meteor round in snapshot.");
    }
}
