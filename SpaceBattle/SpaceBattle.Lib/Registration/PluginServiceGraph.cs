namespace SpaceBattle.Lib;

internal static class PluginServiceGraph
{
    internal static void Validate(IEnumerable<GamePluginPackage> packages)
    {
        var nodes = packages.SelectMany(package => package.Services.Select(entry =>
            (package.Name, entry.Key, Factory: entry.Value))).ToDictionary(node => node.Key, StringComparer.Ordinal);
        var visited = new HashSet<string>(StringComparer.Ordinal);
        var path = new List<string>();
        foreach (var key in nodes.Keys) Visit(key);

        void Visit(string key)
        {
            if (visited.Contains(key)) return;
            var node = nodes[key];
            var label = $"{node.Name}/{key}";
            if (path.Contains(label)) throw Error("Cycle", label);
            path.Add(label);
            foreach (var input in node.Factory.Inputs)
            {
                if (!nodes.TryGetValue(input.Key, out var provider)) throw Error("Missing service", input.Key);
                var target = $"{provider.Name}/{input.Key}";
                if (!input.Type.IsAssignableFrom(provider.Factory.ProvidedType))
                    throw Error($"Expected {input.Type}, found {provider.Factory.ProvidedType}", target);
                if (node.Factory.Shared && !provider.Factory.Shared)
                    throw Error("Shared service captures transient input", target);
                Visit(input.Key);
            }
            path.RemoveAt(path.Count - 1);
            visited.Add(key);
        }

        InvalidOperationException Error(string reason, string target) =>
            new($"{reason}: {string.Join(" -> ", path.Append(target))}");
    }
}
