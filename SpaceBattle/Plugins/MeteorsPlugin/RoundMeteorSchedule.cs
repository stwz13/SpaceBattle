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
    public MeteorFieldSnapshot Save(long next, long index) => new(next, index);

    public long ReadNext(MeteorFieldSnapshot snapshot) => snapshot.NextRound >= 0
        ? snapshot.NextRound : throw new FormatException("Invalid meteor round in snapshot.");
}
