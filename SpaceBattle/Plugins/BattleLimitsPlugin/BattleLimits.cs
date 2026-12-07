namespace SpaceBattle.Lib;

public sealed class BattleLimits
{
    public BattleLimits(int battleSeconds, int projectileSeconds)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(battleSeconds);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(projectileSeconds);
        BattleSeconds = battleSeconds;
        ProjectileSeconds = projectileSeconds;
    }

    public int BattleSeconds { get; }
    public int ProjectileSeconds { get; }
    internal bool RoundBased { get; init; }
}
