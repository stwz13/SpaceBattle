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
        IoCRegistrar.Register(MovementDependencies.Batch.Key, _ => new SingleStepMovementBatch());
        var segments = new WorldMovementSegments(() => Ioc.Resolve<IMovementBatch>(MovementDependencies.Batch.Key));
        IoCRegistrar.Register(WorldCollisionDependencies.MovementSegments, args => args.Length == 0
            ? segments
            : throw new ArgumentException("World movement segments take no arguments."));
        return segments;
    }

    internal void Install(WorldMovementSegments segments)
    {
        IoCRegistrar.Register(WorldCollisionDependencies.Check, args => args is [IReadOnlyCollection<IGameItem> items]
            ? new CallbackCommand(() =>
            {
                foreach (var frame in segments.TakeFrames(items))
                {
                    foreach (var rule in _rules)
                        rule(frame).Execute();
                }
            })
            : throw new ArgumentException("A world collision check requires a snapshot of game items."));
    }
}
