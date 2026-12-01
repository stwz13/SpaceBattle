namespace SpaceBattle.Lib;

public sealed partial class ServerOptions
{
    internal const int DefaultProjectileMaxTicks = 100_000;

    public int ProjectileMaxTicks { get; set; } = DefaultProjectileMaxTicks;
}
