namespace SpaceBattle.Lib;

public sealed class ProjectileLifetimeFactory : IProjectileLifecycleFactory
{
    public const int DefaultMaxTicks = 100_000;

    private readonly int _projectileMaxTicks;

    public ProjectileLifetimeFactory(int projectileMaxTicks)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(projectileMaxTicks);
        _projectileMaxTicks = projectileMaxTicks;
    }

    public IProjectileLifecycle Create(IGameItemStorage storage) =>
        new ProjectileLifetime(storage ?? throw new ArgumentNullException(nameof(storage)), _projectileMaxTicks);
}
