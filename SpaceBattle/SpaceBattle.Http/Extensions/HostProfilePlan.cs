namespace SpaceBattle.Http;

internal static class HostProfilePlan
{
    public static IReadOnlyList<string> Order(IEnumerable<HostProfile> modules)
    {
        var comparer = StringComparer.OrdinalIgnoreCase;
        var providers = new Dictionary<string, HostProfile>(comparer);
        var ordered = new List<string>();
        var active = new HashSet<string>(comparer);
        var complete = new HashSet<string>(comparer);
        foreach (var module in modules)
            foreach (var capability in module.Provides.Prepend(module.Name))
                if (!providers.TryAdd(capability, module))
                    throw new FormatException($"Conflicting providers for '{capability}'.");

        void Visit(string name)
        {
            if (!providers.TryGetValue(name, out var module))
                throw new FormatException($"Missing provider for '{name}'.");
            if (complete.Contains(module.Name)) return;
            if (!active.Add(module.Name)) throw new FormatException($"Dependency cycle at '{name}'.");
            foreach (var requirement in module.Requires) Visit(requirement);
            active.Remove(module.Name);
            complete.Add(module.Name);
            ordered.Add(module.Name);
        }

        foreach (var module in providers.Values) Visit(module.Name);
        return ordered;
    }
}
