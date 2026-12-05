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

    public static void ValidateKeys(
        IEnumerable<GamePluginPackage> plugins, IEnumerable<GamePluginPackage> existing,
        IEnumerable<string> inheritedKeys, IEnumerable<string> stockActions)
    {
        var baseline = existing.ToArray();
        var keys = inheritedKeys.Concat(baseline.SelectMany(Keys)).ToHashSet(StringComparer.Ordinal);
        var actions = stockActions.Concat(baseline.SelectMany(Actions)).ToHashSet(StringComparer.Ordinal);
        var itemKinds = baseline.SelectMany(ItemKinds).ToHashSet(StringComparer.Ordinal);
        var parameters = baseline.SelectMany(Parameters).ToHashSet(StringComparer.Ordinal);
        var sections = baseline.SelectMany(package => package.SnapshotSections.Keys).ToHashSet(StringComparer.Ordinal);

        foreach (var package in plugins)
        {
            Check(keys, Keys(package), package.Name, "IoC key");
            Check(actions, Actions(package), package.Name, "player action");
            Check(itemKinds, ItemKinds(package), package.Name, "item kind");
            Check(parameters, Parameters(package), package.Name, "rule parameter");
            Check(sections, package.SnapshotSections.Keys, package.Name, "snapshot section");
        }
    }

    private static IEnumerable<string> Keys(GamePluginPackage package) => package.CommandKeys.Concat(package.Services.Keys).Concat(package.DependenciesByKey.Keys);
    private static IEnumerable<string> Actions(GamePluginPackage package) => package.Actions.Select(action => action.Name);
    private static IEnumerable<string> ItemKinds(GamePluginPackage package) => package.ItemKinds.Select(kind => kind.Name);
    private static IEnumerable<string> Parameters(GamePluginPackage package) => package.Rules.Select(rule => rule.Name);

    private static void Check(HashSet<string> occupied, IEnumerable<string> names, string package, string category)
    {
        foreach (var name in names)
        {
            if (!occupied.Add(name))
                throw new InvalidOperationException($"Game plugin '{package}' conflicts with {category} '{name}'.");
        }
    }
}
