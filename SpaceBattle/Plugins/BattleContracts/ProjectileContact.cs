namespace SpaceBattle.Lib;

/// <summary>A geometric contact at a fraction of the shared movement interval, from zero through one.</summary>
public readonly record struct ProjectileContact(IGameItem Target, decimal Time);
