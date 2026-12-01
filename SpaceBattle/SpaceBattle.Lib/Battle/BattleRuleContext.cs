namespace SpaceBattle.Lib;

/// <summary>Provides access to the existing projectile lifecycle for the current battle.</summary>
public sealed record BattleRuleContext(
    Func<IGameItem, bool> IsFlyingProjectile,
    Action<IGameItem> RetireProjectile);
