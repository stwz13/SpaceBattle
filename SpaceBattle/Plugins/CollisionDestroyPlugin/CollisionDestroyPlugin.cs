using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class CollisionDestroyPlugin : IGamePlugin
{
    private static readonly GamePluginService<ICollisionReaction> Reaction =
        GamePluginService<ICollisionReaction>.Declare("Plugins.Collisions.Destroy");

    public void Configure(IGamePluginRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.RequireGameStart();
        registration.RegisterService(Reaction, services => new DestroyCollisionReaction(() => services.Undo));
        RegisterIoCDependencyCollisionReactions.RegisterOrder(registration, Reaction);
    }
}
