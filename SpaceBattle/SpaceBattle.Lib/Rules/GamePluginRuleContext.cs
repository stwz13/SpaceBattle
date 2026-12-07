namespace SpaceBattle.Lib;

/// <summary>Declarations contributed by the packages selected for one rules composition.</summary>
public sealed class GamePluginRuleContext
{
    internal static readonly GamePluginRuleContext Empty = new([]);
    private readonly Dictionary<(string Kind, string Name), GamePluginInitialProperty> _initialProperties = [];

    internal GamePluginRuleContext(IEnumerable<GamePluginPackage> packages)
    {
        var declarations = from package in packages
            from property in package.InitialProperties
            from kind in property.Kinds
            group (package.Name, Property: property) by (Kind: kind, property.Name);
        foreach (var group in declarations.OrderBy(group => group.Key.Kind, StringComparer.Ordinal)
            .ThenBy(group => group.Key.Name, StringComparer.Ordinal))
        {
            var entries = group.ToArray();
            if (entries.Length > 1)
                throw new ArgumentException($"Conflicting starting property '{group.Key.Kind}.{group.Key.Name}' in packages: "
                    + string.Join(", ", entries.Select(entry => entry.Name).Order(StringComparer.Ordinal)) + ".");
            _initialProperties.Add(group.Key, entries[0].Property);
        }
    }

    public GamePluginInitialProperty? StartingProperty(string kind, string name) => _initialProperties.GetValueOrDefault((kind, name));
}
