using SpaceBattle.Lib;

namespace SpaceBattle.PluginFixtures;

public interface IMovingBack : IMoving { }

public sealed class MoveBackCommand(IMovingBack moving) : ICommand
{
    private readonly IMovingBack _moving = moving ?? throw new ArgumentNullException(nameof(moving));

    public void Execute() =>
        _moving.Position += new Vector(_moving.Velocity.Coordinates.Select(value => checked(-value)).ToArray());
}

public sealed class ReverseMovementPlugin : IGamePlugin
{
    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterGeneratedCommand<MoveBackCommand>(GeneratedNames.CommandDependency(typeof(MoveCommand)));
        registration.ActivateAfterTick();
    }
}
