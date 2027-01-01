using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class CollisionKnockbackPlugin : IGamePlugin
{
    private static readonly GamePluginService<ICollisionReaction> Reaction =
        GamePluginService<ICollisionReaction>.Declare("Plugins.Collisions.Knockback");

    public void Configure(IGamePluginRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.RequireGameStart();
        registration.RegisterService(Reaction, services => new KnockbackCollisionReaction(() => services.Undo));
        RegisterIoCDependencyCollisionReactions.RegisterOrder(registration, Reaction);
    }
}
