namespace SpaceBattle.Lib;

/// <summary>A candidate hit in the current collision frame.</summary>
public readonly record struct ProjectileHit(IGameItem Projectile, IGameItem Target, decimal Time);
