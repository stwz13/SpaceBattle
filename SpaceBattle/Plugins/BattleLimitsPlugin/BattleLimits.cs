namespace SpaceBattle.Lib;

public sealed class BattleLimits
{
    public BattleLimits(int battleRounds, int projectileRounds)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(battleRounds);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(projectileRounds);
        BattleRounds = battleRounds;
        ProjectileRounds = projectileRounds;
    }

    public int BattleRounds { get; }
    public int ProjectileRounds { get; }
}
