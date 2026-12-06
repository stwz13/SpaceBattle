using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class CollisionPlugin : IGamePlugin
{
    private static readonly GamePluginService<IProjectileCollisionDetector> Detector = new(BattleMechanicDependencies.CollisionDetector);

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RequireDependency(WorldCollisionDependencies.Check);
        registration.RequireDependency(BattleMechanicDependencies.ProjectileLifecycle);
        registration.RequireDependency(BattleMechanicDependencies.Ships);
        registration.RequireDependency("Context.Hit");
        registration.RegisterService(Detector, _ => new SegmentProjectileCollisionDetector());
        registration.RegisterMacro(BattleMechanicDependencies.CollisionFrameMacro);
        registration.RegisterMacroStep(BattleMechanicDependencies.CollisionsMacro, "Plugins.Collisions.Check", (services, args) =>
            services.Resolve<ICommand>(WorldCollisionDependencies.Check, args));
        registration.RegisterCommand(WorldCollisionDependencies.CheckFrame, (services, args) =>
            services.Resolve<ICommand>(BattleMechanicDependencies.CollisionFrame, args));
        registration.RegisterMacroStep(BattleMechanicDependencies.CollisionFrameMacro, "Plugins.Collisions.ProjectileHits", (services, args) =>
        {
            var lifecycle = services.Resolve<IProjectileLifecycle>(BattleMechanicDependencies.ProjectileLifecycle);
            return new CheckProjectileHitsCommand((WorldCollisionFrame)args[0], lifecycle.IsFlying,
                services.Resolve<IBattleShipClassifier>(BattleMechanicDependencies.Ships),
                services.Resolve<IProjectileCollisionDetector>(Detector.Key), new SequentialProjectileHitOrder(),
                (source, target) => new MacroCommand([
                    services.Resolve<ICommand>("Context.Hit", new CommandContext(new Dictionary<string, IGameItem>
                    {
                        ["Source"] = source,
                        ["Target"] = target
                    })),
                    new CallbackCommand(() => lifecycle.Retire(source))
                ]), useSweptPointBounds: true);
        });
    }
}
