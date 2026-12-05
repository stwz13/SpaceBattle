using System.Reflection;
using App;

namespace SpaceBattle.Lib;

internal static class GeneratedStrategyRegistration
{
    public static void Execute(IEnumerable<Type> interfaces, IReadOnlyList<(Type Command, Type Interface)> commands,
        IEnumerable<Dependency> dependencies)
    {
        var views = interfaces.ToArray();
        if (views.Length == 0 && commands.Count == 0) return;

        var generator = new GeneratedStrategyCompiler(
            Ioc.Resolve<IAdapterSourceBuilder>("CodeGeneration.AdapterSourceBuilder"),
            Ioc.Resolve<IStrategySourceBuilder>("CodeGeneration.StrategySourceBuilder"),
            Ioc.Resolve<ISourceCompiler>("CodeGeneration.SourceCompiler"));
        foreach (var binding in generator.Prepare(views, commands, dependencies))
            Ioc.Resolve<App.ICommand>("IoC.Register", binding.Key, binding.Create).Execute();
    }
}
