using SpaceBattle.Lib;

public sealed class LegacyBattleProbe : IGamePlugin
{
    private static readonly GamePluginService<IProjectileLifecycle> Lifecycle;

    // Force the v1 declaration before construction, even when Configure is never called.
    static LegacyBattleProbe() =>
        Lifecycle = GamePluginService<IProjectileLifecycle>.Declare("World.State.ProjectileLifecycle");

    public void Configure(IGamePluginRegistration registration) =>
        registration.RegisterService(Lifecycle, services =>
            services.Resolve<IProjectileLifecycle>("Plugins.Probe.Instance"));
}
