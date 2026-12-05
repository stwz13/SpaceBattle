namespace SpaceBattle.Lib;

internal sealed class GeneratedStrategyPreparation(
    IAdapterSourceBuilder adapterBuilder, IStrategySourceBuilder strategyBuilder, ISourceCompiler compiler,
    Func<string, object[], object> resolve)
{
    private readonly GeneratedStrategyCompiler _compiler = new(adapterBuilder, strategyBuilder, compiler);
    private readonly GeneratedPropertyBindings _properties = new(resolve);

    public IReadOnlyList<GeneratedStrategy> Prepare(IEnumerable<Type> interfaces,
        IReadOnlyList<(Type Command, Type Interface)> commands, IEnumerable<Dependency> dependencies)
    {
        var views = interfaces.Distinct().ToArray();
        foreach (var view in views)
        {
            if (view == null || !InterfaceInspector.IsAdaptable(view))
            {
                throw new ArgumentException($"The type {view} is not an adaptable interface.", nameof(interfaces));
            }
        }
        if (views.Length == 0 && commands.Count == 0) return [];

        var properties = _properties.Build(views, dependencies.Distinct().ToArray());
        var factories = _compiler.Compile(views, commands);
        return [.. properties, .. factories];
    }
}
