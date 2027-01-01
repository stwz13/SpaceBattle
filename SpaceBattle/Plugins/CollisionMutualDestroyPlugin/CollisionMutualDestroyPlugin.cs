using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class CollisionMutualDestroyPlugin : IGamePlugin
{
    private static readonly GamePluginService<ICollisionReaction> Reaction =
        GamePluginService<ICollisionReaction>.Declare("Plugins.Collisions.MutualDestroy");

    public void Configure(IGamePluginRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.RequireGameStart();
        registration.RequireDependency(BattleServices.Ships);
        registration.RegisterService(Reaction, services => new MutualDestroyCollisionReaction(
            services.Resolve<IBattleShipClassifier>(BattleServices.Ships.Key), () => services.Undo));
        RegisterIoCDependencyCollisionReactions.RegisterOrder(registration, Reaction);
    }
}
