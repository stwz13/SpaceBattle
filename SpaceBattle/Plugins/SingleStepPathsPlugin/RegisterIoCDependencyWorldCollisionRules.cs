using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyWorldCollisionRules : ICommand
{
    private readonly Func<WorldCollisionFrame, ICommand>[] _rules;

    public RegisterIoCDependencyWorldCollisionRules(IEnumerable<Func<WorldCollisionFrame, ICommand>> rules)
    {
        ArgumentNullException.ThrowIfNull(rules);
        _rules = rules.ToArray();
    }

    public void Execute() => Install(RegisterSegments());

    internal static WorldMovementSegments RegisterSegments()
    {
        var segments = new WorldMovementSegments();
        IoCRegistrar.Register(WorldCollisionDependencies.MovementSegments, args => args.Length == 0
            ? segments
            : throw new ArgumentException("World movement segments take no arguments."));
        IoCRegistrar.Register("World.Collisions.MovementSegments", args =>
            Ioc.Resolve<WorldMovementSegments>(WorldCollisionDependencies.MovementSegments, args));
        return segments;
    }

    internal void Install(WorldMovementSegments segments)
        => Bind(segments, (key, create) => IoCRegistrar.Register(key, args => create(args)));

    internal void Bind(WorldMovementSegments segments, Action<string, Func<object[], ICommand>> register)
    {
        register(WorldCollisionDependencies.CheckFrame, args => args is [WorldCollisionFrame frame]
            ? new CallbackCommand(() =>
            {
                foreach (var rule in _rules)
                    rule(frame).Execute();
            })
            : throw new ArgumentException("The collision rules require a frame."));
        register(WorldCollisionDependencies.Check, args => args is [IReadOnlyCollection<IGameItem> items]
            ? new CallbackCommand(() =>
                Ioc.Resolve<ICommand>(WorldCollisionDependencies.CheckFrame, segments.TakeFrame(items)).Execute())
            : throw new ArgumentException("A world collision check requires a snapshot of game items."));
    }
}
