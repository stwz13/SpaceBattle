namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyGameWorldFactory(IGameWorldFactory factory) : ICommand
{
    private readonly IGameWorldFactory _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    public void Execute()
    {
        IoCRegistrar.Register(GameWorldDependencies.Factory, _ => _factory);
        IoCRegistrar.Register(BattleContextDependencies.Factory, _ => new BattleContextAdapter(_factory));
    }
}
