namespace SpaceBattle.Lib;

internal sealed class BattleTimePolicy(BattleLimits? limits) : IBattleTimePolicy
{
    private readonly TimeSpan? _battle = limits is null ? null : TimeSpan.FromSeconds(limits.BattleSeconds);
    private readonly TimeSpan? _projectile = limits is null ? null : TimeSpan.FromSeconds(limits.ProjectileSeconds);

    public bool IsBattleExpired(TimeSpan elapsed) => _battle is { } limit && elapsed >= limit;
    public bool IsProjectileExpired(TimeSpan elapsed) => _projectile is { } limit && elapsed >= limit;
}
