namespace SpaceBattle.Lib;

public static partial class ShootingDependencies
{
    public const string Factory = "Plugins.Shooting.Factory";

    public static IReadOnlyList<Dependency> All { get; } = Array.AsReadOnly(new[]
    {
        new Dependency(typeof(IShooting), nameof(IShooting.ProjectileFactory), Factory),
        new Dependency(typeof(IShooting), nameof(IShooting.Storage), GameItemStorageDependencies.Storage)
    });
}
