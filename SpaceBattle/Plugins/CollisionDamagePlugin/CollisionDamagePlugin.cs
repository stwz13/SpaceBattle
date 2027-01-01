using Platform.Runtime;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

[DependsOn("damage-v1")]
public sealed class CollisionDamagePlugin : IGamePlugin
{
    private const string Hit = "Context.Hit";
    private static readonly GamePluginService<ICollisionReaction> Reaction =
        GamePluginService<ICollisionReaction>.Declare("Plugins.Collisions.Damage");

    public void Configure(IGamePluginRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.RequireGameStart();
        registration.RequireDependency<ICommand>(Hit);
        registration.RegisterService(Reaction, services => new DamageCollisionReaction(
            (source, target) => services.Resolve<ICommand>(Hit, new CommandContext(new Dictionary<string, IGameItem>
            {
                ["Source"] = source,
                ["Target"] = target
            })),
            new GameItem(new Dictionary<string, object> { [nameof(IDamageSource.Damage)] = 1 })));
        RegisterIoCDependencyCollisionReactions.RegisterOrder(registration, Reaction);
    }
}
