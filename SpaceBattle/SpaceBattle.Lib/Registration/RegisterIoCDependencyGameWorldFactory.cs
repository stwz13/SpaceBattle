namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyGameWorldFactory(IGameWorldFactory factory) : ICommand
{
    private readonly IGameWorldFactory _factory = factory ?? throw new ArgumentNullException(nameof(factory));

    public void Execute()
    {
        IoCRegistrar.Register(GameWorldDependencies.Factory, _ => _factory);
        LegacyWorldBindings.RegisterFactory(_factory);
    }

    internal static IGameWorld Create(string id)
    {
        var world = App.Ioc.Resolve<IGameWorldFactory>(GameWorldDependencies.Factory).Create(id);
        if (world is null || world.Id != id || world.Storage is null)
            throw new InvalidOperationException($"The world factory must provide storage for game '{id}'.");
        return world;
    }
}
