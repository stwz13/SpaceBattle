using App;

namespace SpaceBattle.Lib;

internal static class GeneratedStrategyRegistration
{
    public static void Execute(IEnumerable<Type> interfaces, IReadOnlyList<(Type Command, Type Interface)> commands,
        IEnumerable<Dependency> dependencies)
    {
        var views = interfaces.ToArray();
        if (views.Length == 0 && commands.Count == 0) return;

        var preparation = new GeneratedStrategyPreparation(
            Ioc.Resolve<IAdapterSourceBuilder>("CodeGeneration.AdapterSourceBuilder"),
            Ioc.Resolve<IStrategySourceBuilder>("CodeGeneration.StrategySourceBuilder"),
            Ioc.Resolve<ISourceCompiler>("CodeGeneration.SourceCompiler"),
            Ioc.Resolve<object>);
        foreach (var binding in preparation.Prepare(views, commands, dependencies))
            IoCRegistrar.Register(binding.Key, binding.Create);
    }
}
