using Platform.Runtime;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class ShipCollisionsPlugin : IGamePlugin
{
    private static readonly ICommand NoEffect = new CallbackCommand(() => { });

    public void Configure(IGamePluginRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.RequireGameStart();
        registration.RequireDependency(BattleServices.Ships);
        registration.RequireDependency(CollisionDependencies.FrameDetector);
        registration.RegisterMacroStep(BattleMechanicDependencies.CollisionFrameMacro, "Plugins.Collisions.ShipContacts",
            (services, args) => new CheckShipContactsCommand((WorldCollisionFrame)args[0],
                services.Resolve<IBattleShipClassifier>(BattleServices.Ships.Key),
                services.Resolve<IFrameCollisionDetector>(CollisionDependencies.FrameDetector.Key),
                (source, target) => RegisterIoCDependencyCollisionReactions.Contact(services, source, target,
                    () => NoEffect, () => { })));
    }
}
