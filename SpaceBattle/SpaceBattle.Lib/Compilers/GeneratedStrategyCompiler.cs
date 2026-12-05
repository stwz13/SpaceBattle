using System.Reflection;
using App;

namespace SpaceBattle.Lib;

internal sealed class GeneratedStrategyCompiler(
    IAdapterSourceBuilder adapterBuilder, IStrategySourceBuilder strategyBuilder, ISourceCompiler compiler)
{
    private readonly IAdapterSourceBuilder _adapterBuilder = adapterBuilder ?? throw new ArgumentNullException(nameof(adapterBuilder));
    private readonly IStrategySourceBuilder _strategyBuilder = strategyBuilder ?? throw new ArgumentNullException(nameof(strategyBuilder));
    private readonly ISourceCompiler _compiler = compiler ?? throw new ArgumentNullException(nameof(compiler));

    public IReadOnlyList<GeneratedStrategy> Compile(IReadOnlyList<Type> views, IReadOnlyList<(Type Command, Type Interface)> commands)
    {
        var source = $"namespace {GeneratedNames.Namespace}\n{{\n"
            + string.Concat(views.Select(_adapterBuilder.Build))
            + _strategyBuilder.Build(views, commands) + "}\n";
        var references = views.SelectMany(TypeAssemblies)
            .Concat(views.SelectMany(view => view.GetInterfaces()).SelectMany(TypeAssemblies))
            .Concat(views.SelectMany(InterfaceInspector.Properties)
                .SelectMany(property => TypeAssemblies(property.PropertyType)))
            .Concat(commands.Select(command => command.Command.Assembly))
            .Append(typeof(IGameItem).Assembly)
            .Append(typeof(Ioc).Assembly)
            .Distinct();
        var strategies = _compiler.Compile(source, references).GetType(GeneratedNames.StrategiesFullName)!;

        var bindings = new List<GeneratedStrategy>(views.Count + commands.Count);
        foreach (var view in views)
        {
            bindings.Add(new GeneratedStrategy(GeneratedNames.AdapterDependency(view), view,
                strategies.GetMethod(GeneratedNames.AdapterMethod(view))!.CreateDelegate<Func<object[], object>>()));
        }
        foreach (var (command, _) in commands)
        {
            bindings.Add(new GeneratedStrategy(GeneratedNames.CommandDependency(command), command,
                strategies.GetMethod(GeneratedNames.CommandMethod(command))!.CreateDelegate<Func<object[], object>>()));
        }
        return bindings;
    }

    private static IEnumerable<Assembly> TypeAssemblies(Type type) => new[] { type.Assembly }
        .Concat(type.GetGenericArguments().SelectMany(TypeAssemblies))
        .Concat(type.HasElementType ? TypeAssemblies(type.GetElementType()!) : Array.Empty<Assembly>());
}
