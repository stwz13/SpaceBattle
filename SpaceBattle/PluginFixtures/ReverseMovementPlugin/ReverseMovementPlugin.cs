using SpaceBattle.Lib;

namespace SpaceBattle.PluginFixtures;

public sealed class ReverseMovementPlugin : IGamePlugin
{
    public void Configure(IGamePluginRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.RegisterCommand(GeneratedNames.CommandDependency(typeof(MoveCommand)), (services, args) =>
            new MoveBackCommand(services.Resolve<IMoving>(GeneratedNames.AdapterDependency(typeof(IMoving)), args)));
        registration.ActivateAfterTick();
    }
}

public sealed class MoveBackCommand(IMoving moving) : ICommand
{
    private readonly IMoving _moving = moving ?? throw new ArgumentNullException(nameof(moving));

    public void Execute() =>
        _moving.Position += new Vector(_moving.Velocity.Coordinates.Select(value => checked(-value)).ToArray());
}
