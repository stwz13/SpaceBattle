using SpaceBattle.Lib;

public sealed class BattleServiceProbe : IGamePlugin
{
    private static readonly GamePluginService<IProjectileLifecycle> Lifecycle;

    // Force the typed declaration before construction, even when Configure is never called.
    static BattleServiceProbe() =>
        Lifecycle = BattleServices.Projectiles;

    public void Configure(IGamePluginRegistration registration) =>
        registration.RegisterService(Lifecycle, services =>
            services.Resolve<IProjectileLifecycle>("Plugins.Probe.Instance"));
}
