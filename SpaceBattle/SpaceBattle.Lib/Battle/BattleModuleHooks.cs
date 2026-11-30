namespace SpaceBattle.Lib;

public sealed class BattleModuleHooks
{
    public BattleModuleLifecycle? Lifecycle { get; init; }
    public Func<IReadOnlyCollection<IGameItem>, ICommand>? BeforeCollisions { get; init; }
    public Func<WorldCollisionFrame, ICommand>? Collisions { get; init; }
    public Func<IReadOnlyCollection<IGameItem>, ICommand>? AfterCollisions { get; init; }
}
