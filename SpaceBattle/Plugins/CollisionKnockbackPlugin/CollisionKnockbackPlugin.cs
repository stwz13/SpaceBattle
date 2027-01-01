using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class CollisionKnockbackPlugin : IGamePlugin
{
    private static readonly GamePluginService<ICollisionReaction> Reaction =
        GamePluginService<ICollisionReaction>.Declare("Plugins.Collisions.Knockback");

    private static readonly string Velocity = GeneratedNames.PropertyDependency(
        typeof(IMoving), typeof(IMoving).GetProperty(nameof(IMoving.Velocity))!);

    internal static Vector? ReadVelocity(IGameItem source)
    {
        if (BattleItemProperties.Read<Vector>(source, nameof(IMoving.Velocity)) is { } stored) return stored;
        if (BattleItemProperties.Read(source, "Speed") is not int ||
            BattleItemProperties.Read<Angle>(source, nameof(IRotating.Direction)) is null) return null;

        return ScopeExecution.TryResolve<Vector>(Velocity, out var velocity, source) ? velocity : null;
    }

    public void Configure(IGamePluginRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.RequireGameStart();
        registration.RegisterService(Reaction, services => new KnockbackCollisionReaction(() => services.Undo, ReadVelocity));
        RegisterIoCDependencyCollisionReactions.RegisterOrder(registration, Reaction);
    }
}
