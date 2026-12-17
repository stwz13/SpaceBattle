namespace SpaceBattle.Lib;

// Keep the original public types and IoC keys in their original assembly for compiled clients.
internal static class LegacyWorldBindings
{
    public static void RegisterFactory(IGameWorldFactory factory) =>
        IoCRegistrar.Register(BattleContextDependencies.Factory, _ => new BattleContextAdapter(factory));

    public static void RegisterContext(IGameWorld world)
    {
        var legacy = new Lazy<IBattleContext>(() => BattleContextAdapter.Adapt(world));
        IoCRegistrar.Register(BattleContextDependencies.Context, _ => legacy.Value);
    }
}
