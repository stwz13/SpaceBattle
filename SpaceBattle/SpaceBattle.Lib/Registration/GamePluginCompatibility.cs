namespace SpaceBattle.Lib;

internal static class GamePluginCompatibility
{
    public static GamePluginPackage[] Order(IEnumerable<GamePluginPackage> packages)
    {
        var selected = packages.ToArray();
        var byName = selected.ToDictionary(package => package.Name, StringComparer.Ordinal);
        var ordered = new List<GamePluginPackage>(selected.Length);
        var visiting = new HashSet<string>(StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        foreach (var package in selected) Visit(package);
        PluginProfile.CheckCapabilities(ordered);
        return ordered.ToArray();

        void Visit(GamePluginPackage package)
        {
            if (visited.Contains(package.Name)) return;
            if (!visiting.Add(package.Name))
                throw new InvalidOperationException($"Cyclic game plugin dependencies involving '{package.Name}'.");

            foreach (var dependency in package.Dependencies)
            {
                if (!byName.TryGetValue(dependency, out var provider))
                    throw new InvalidOperationException($"Game plugin '{package.Name}' requires package '{dependency}' in this game.");
                Visit(provider);
            }

            visiting.Remove(package.Name);
            visited.Add(package.Name);
            ordered.Add(package);
        }
    }

    public static void ValidateKeys(IEnumerable<GamePluginPackage> plugins, IEnumerable<string> inheritedKeys)
    {
        var packages = plugins.ToArray();
        var keys = inheritedKeys.ToHashSet(StringComparer.Ordinal);
        var actions = new HashSet<string>(StringComparer.Ordinal);
        var itemKinds = new HashSet<string>(StringComparer.Ordinal);
        var parameters = new HashSet<string>(StringComparer.Ordinal);
        var sections = new HashSet<string>(StringComparer.Ordinal);
        var components = new HashSet<(string Category, string Name)>();

        foreach (var package in packages)
        {
            Check(keys, Keys(package), package.Name, "IoC key");
            Check(actions, Actions(package), package.Name, "player action");
            Check(itemKinds, ItemKinds(package), package.Name, "item kind");
            Check(parameters, Parameters(package), package.Name, "rule parameter");
            Check(sections, package.SnapshotSections.Keys, package.Name, "snapshot section");
            Check(components, package.RuleComponents.Select(component => (component.Category, component.Name)),
                package.Name, "rule component");
        }
        PluginServiceGraph.Validate(packages);
        var providers = packages.SelectMany(package => package.CommandKeys
            .Select(key => KeyValuePair.Create(key, typeof(ICommand)))
            .Concat(package.Services.Select(pair => KeyValuePair.Create(pair.Key, pair.Value.ProvidedType)))
            .Concat(package.DependencyTypes)).ToDictionary();
        foreach (var (key, expected) in packages.SelectMany(package => package.Requirements))
        {
            if (!providers.TryGetValue(key, out var provided))
                throw new InvalidOperationException($"No plugin provides required dependency '{key}'.");
            if (!expected.IsAssignableFrom(provided))
                throw new InvalidOperationException($"Dependency '{key}' requires {expected}, provider declares {provided}.");
        }
    }

    private static IEnumerable<string> Keys(GamePluginPackage package) => package.CommandKeys.Concat(package.Services.Keys).Concat(package.DependenciesByKey.Keys);
    private static IEnumerable<string> Actions(GamePluginPackage package) => package.Actions.Select(action => action.Name);
    private static IEnumerable<string> ItemKinds(GamePluginPackage package) => package.ItemKinds.Select(kind => kind.Name);
    private static IEnumerable<string> Parameters(GamePluginPackage package) => package.Rules.Select(rule => rule.Name);

    private static void Check<T>(HashSet<T> occupied, IEnumerable<T> names, string package, string category)
    {
        foreach (var name in names)
        {
            if (!occupied.Add(name))
                throw new InvalidOperationException($"Game plugin '{package}' conflicts with {category} '{name}'.");
        }
    }
}
