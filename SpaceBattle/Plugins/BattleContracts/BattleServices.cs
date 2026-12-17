using SpaceBattle.Lib;

[assembly: PluginServiceAlias(typeof(IProjectileLifecycle), BattleServices.LifetimeKey,
    BattleMechanicDependencies.ProjectileLifecycle, shared: true)]
[assembly: PluginServiceAlias(typeof(IBattleShipClassifier), BattleServices.ShipsKey, BattleMechanicDependencies.Ships)]
[assembly: PluginServiceAlias(typeof(IProjectileCollisionDetector), BattleServices.DetectorKey, BattleMechanicDependencies.CollisionDetector)]
[assembly: PluginServiceAlias(typeof(Func<BattleProgress>), BattleServices.ProgressKey, "Battle.Progress")]

namespace SpaceBattle.Lib;

public static partial class BattleServices
{
    internal const string LifetimeKey = "Plugins.Battle.ProjectileLifecycle";
    internal const string ShipsKey = "Plugins.Battle.ShipClassifier";
    internal const string DetectorKey = "Plugins.Battle.ProjectileCollisionDetector";
    internal const string ProgressKey = "Plugins.Battle.CurrentProgress";

    public static GamePluginService<IProjectileLifecycle> Projectiles { get; } =
        GamePluginService<IProjectileLifecycle>.Declare(LifetimeKey);
    public static GamePluginService<IBattleShipClassifier> Ships { get; } =
        GamePluginService<IBattleShipClassifier>.DeclareTransient(ShipsKey);
    public static GamePluginService<IProjectileCollisionDetector> Detector { get; } =
        GamePluginService<IProjectileCollisionDetector>.DeclareTransient(DetectorKey);
    public static GamePluginService<Func<BattleProgress?>> CurrentProgress { get; } =
        GamePluginService<Func<BattleProgress?>>.DeclareTransient(ProgressKey);
}
