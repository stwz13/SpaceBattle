using System.Reflection;

namespace SpaceBattle.Lib;

internal sealed class GeneratedPropertyBindings(Func<string, object[], object> resolve)
{
    private readonly Func<string, object[], object> _resolve = resolve ?? throw new ArgumentNullException(nameof(resolve));

    public IReadOnlyList<GeneratedStrategy> Build(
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
                        strategies.Add(new GeneratedStrategy(key, view, args => _resolve(strategy, args), Dependency: strategy));
                    }
                }
                if (property.CanWrite)
                {
                    strategies.Add(new GeneratedStrategy(key + ".Set", view, args =>
                        ((Func<PropertyInfo, IGameItem, object, ICommand>)_resolve(GeneratedNames.PropertyWriter, []))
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
}
