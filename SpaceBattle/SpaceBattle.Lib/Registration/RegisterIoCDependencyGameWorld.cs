namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyGameWorld(IGameWorld world) : ICommand
{
    private readonly IGameWorld _world = world ?? throw new ArgumentNullException(nameof(world));

    public void Execute()
    {
        new RegisterIoCDependencyGameItemStorage(_world.Storage).Execute();
        IoCRegistrar.Register(GameWorldDependencies.Context, _ => _world);
        var legacy = new Lazy<IBattleContext>(() => BattleContextAdapter.Adapt(_world));
        IoCRegistrar.Register(BattleContextDependencies.Context, _ => legacy.Value);
    }
}
