using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public sealed record PluginProfile(int Contract = 1, int Rules = 1)
{
    public IReadOnlyList<string> Provides { get; init; } = [];
    public IReadOnlyList<string> Requires { get; init; } = [];
    public IReadOnlyList<PluginSectionSchema> Sections { get; init; } = [];

    internal PluginProfile Freeze(string name, IEnumerable<string> registered)
    {
        if (Contract < 1 || Rules < 1 || Provides.Concat(Requires).Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException($"Invalid version or capability for '{name}'.");
        var keys = registered.ToHashSet(StringComparer.Ordinal);
        foreach (var section in Sections)
            if (!keys.Remove(section.Name))
                throw new ArgumentException($"Unknown or repeated section '{section.Name}' for '{name}'.");
        return this with
        {
            Provides = Provides.Distinct().Order(StringComparer.Ordinal).ToArray(),
            Requires = Requires.Distinct().Order(StringComparer.Ordinal).ToArray(),
            Sections = Sections.Concat(keys.Order(StringComparer.Ordinal)
                .Select(key => new PluginSectionSchema(key, 1, false, _ => true))).ToArray()
        };
    }

    internal static void CheckCapabilities(IEnumerable<GamePluginPackage> packages)
    {
        var available = packages.SelectMany(p => p.Profile.Provides).ToHashSet(StringComparer.Ordinal);
        foreach (var package in packages)
            foreach (var key in package.Profile.Requires)
                if (!available.Contains(key))
                    throw new InvalidOperationException($"Module '{package.Name}' requires capability '{key}'.");
    }
}
