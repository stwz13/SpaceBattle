using System.Reflection;
using App;

namespace SpaceBattle.Lib;

internal sealed class GeneratedStrategyCompiler(
    IAdapterSourceBuilder adapterBuilder, IStrategySourceBuilder strategyBuilder, ISourceCompiler compiler)
{
    public IReadOnlyList<GeneratedStrategy> Prepare(IEnumerable<Type> interfaces, IReadOnlyList<(Type Command, Type Interface)> commands,
        IEnumerable<Dependency> dependencies)
    {
        var views = interfaces.Distinct().ToArray();
        foreach (var view in views)
        {
            if (view == null || !InterfaceInspector.IsAdaptable(view))
            {
                throw new ArgumentException($"The type {view} is not an adaptable interface.", nameof(interfaces));
            }
        }
        if (views.Length == 0 && commands.Count == 0)
        {
            return [];
        }

        var bindings = PropertyStrategies(views, dependencies.Distinct().ToArray());
        var source = $"namespace {GeneratedNames.Namespace}\n{{\n"
            + string.Concat(views.Select(adapterBuilder.Build))
            + strategyBuilder.Build(views, commands) + "}\n";
        var references = views.SelectMany(TypeAssemblies)
            .Concat(views.SelectMany(view => view.GetInterfaces()).SelectMany(TypeAssemblies))
            .Concat(views.SelectMany(InterfaceInspector.Properties)
                .SelectMany(property => TypeAssemblies(property.PropertyType)))
            .Concat(commands.Select(command => command.Command.Assembly))
            .Append(typeof(IGameItem).Assembly)
            .Append(typeof(Ioc).Assembly)
            .Distinct();
        var strategies = compiler.Compile(source, references).GetType(GeneratedNames.StrategiesFullName)!;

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

    private static List<GeneratedStrategy> PropertyStrategies(
        IEnumerable<Type> views, IReadOnlyList<Dependency> dependencies)
    {
        var strategies = new List<GeneratedStrategy>();
        foreach (var view in views)
        {
            foreach (var property in InterfaceInspector.Properties(view))
            {
                var name = property.Name;
                var key = GeneratedNames.PropertyDependency(view, property);
                if (property.CanRead)
                {
                    var dependency = FindDependency(view, property, dependencies);
                    if (dependency == null)
                    {
                        var inherited = property.DeclaringType == view ? null
                            : GeneratedNames.PropertyDependency(property.DeclaringType!, property);
                        strategies.Add(new GeneratedStrategy(key, view, args => ((IGameItem)args[0]).GetProperty(name), inherited));
                    }
                    else
                    {
                        var strategy = dependency.Strategy;
                        strategies.Add(new GeneratedStrategy(key, view, args => Ioc.Resolve<object>(strategy, args), Dependency: strategy));
                    }
                }
                if (property.CanWrite)
                {
                    strategies.Add(new GeneratedStrategy(key + ".Set", view, args =>
                        Ioc.Resolve<Func<PropertyInfo, IGameItem, object, ICommand>>(GeneratedNames.PropertyWriter)
                            (property, (IGameItem)args[0], args[1])));
                }
            }
        }
        return strategies;
    }

    private static Dependency? FindDependency(Type view, PropertyInfo property, IEnumerable<Dependency> dependencies)
    {
        var candidates = dependencies.Where(dependency => dependency.Property == property.Name
            && dependency.Interface.IsAssignableFrom(view)
            && property.DeclaringType!.IsAssignableFrom(dependency.Interface)
            && DescribesProperty(dependency.Interface, property)).ToArray();
        var mostSpecific = candidates.Where(dependency => !candidates.Any(other =>
            other.Interface != dependency.Interface && dependency.Interface.IsAssignableFrom(other.Interface))).ToArray();
        if (mostSpecific.Length > 1)
        {
            throw new InvalidOperationException($"Ambiguous dependency for {view.FullName}.{property.Name}.");
        }
        return mostSpecific.SingleOrDefault();
    }

    private static bool DescribesProperty(Type description, PropertyInfo property)
    {
        var own = description.GetProperties().Where(candidate => candidate.Name == property.Name).ToArray();
        return own.Length == 0 || own.Any(candidate => candidate.DeclaringType == property.DeclaringType);
    }

    private static IEnumerable<Assembly> TypeAssemblies(Type type) => new[] { type.Assembly }
        .Concat(type.GetGenericArguments().SelectMany(TypeAssemblies))
        .Concat(type.HasElementType ? TypeAssemblies(type.GetElementType()!) : Array.Empty<Assembly>());
}
