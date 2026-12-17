using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal sealed class ModuleSnapshotAdapter(Func<string, GamePluginPackage> load)
{
    internal const string Key = "moduleVersions";
    internal const string Prepared = "GamePlugins.PreparedPackages";

    public static JsonNode? Capture(GamePluginPackage[] active, GamePluginPackage[] pending)
    {
        return new JsonObject
        {
            ["format"] = 1,
            ["active"] = Describe(active),
            ["pending"] = Describe(pending)
        };
    }

    private static JsonObject Describe(IEnumerable<GamePluginPackage> packages)
    {
        var result = new JsonObject();
        foreach (var package in packages)
        {
            var profile = package.Profile;
            var sections = new JsonObject();
            foreach (var schema in profile.Sections)
                sections.Add(schema.Name, new JsonObject { ["version"] = schema.Version, ["required"] = schema.Required });
            result.Add(package.Name, new JsonObject
            {
                ["contract"] = profile.Contract,
                ["rules"] = profile.Rules,
                ["dependencies"] = System.Text.Json.JsonSerializer.SerializeToNode(package.Dependencies),
                ["requires"] = System.Text.Json.JsonSerializer.SerializeToNode(profile.Requires),
                ["sections"] = sections
            });
        }
        return result;
    }

    public void Prepare(JsonObject extensions)
    {
        var packages = new Dictionary<string, GamePluginPackage>(StringComparer.Ordinal);
        var manifest = extensions[Key] as JsonObject;
        if (!extensions.ContainsKey(Key) && !extensions.ContainsKey("gamePlugins") &&
            !extensions.ContainsKey("pendingGamePlugins") && !extensions.ContainsKey("pluginState")) return;
        if (manifest?["format"]?.GetValue<int>() != 1)
            throw new FormatException("Invalid module manifest format.");
        var state = extensions["pluginState"]?.AsObject() ?? new JsonObject();
        Check("active", extensions["gamePlugins"], state);
        Check("pending", extensions["pendingGamePlugins"], null);
        extensions.Remove(Key);
        IoCRegistrar.Register(Prepared, _ => packages);

        void Check(string group, JsonNode? selection, JsonObject? data)
        {
            var names = (selection is JsonObject plan ? plan["packages"] : selection)?.AsArray() ?? [];
            var saved = manifest?[group] as JsonObject;
            if (saved?.Count != names.Count)
                throw new FormatException($"Inconsistent {group} module list.");
            var selected = new List<GamePluginPackage>();
            var owners = new HashSet<string>(StringComparer.Ordinal);
            foreach (var item in names)
            {
                var name = item?.GetValue<string>() ?? throw new FormatException("Missing module name.");
                if (!packages.TryGetValue(name, out var package))
                {
                    package = load(name);
                    if (package.Name != name) throw new FormatException($"Expected module '{name}', got '{package.Name}'.");
                    packages.Add(name, package);
                }
                selected.Add(package);
                var entry = saved?[name] as JsonObject;
                if (entry == null) throw new FormatException($"Missing manifest for '{name}'.");
                if (entry["sections"] is JsonObject declarations)
                    foreach (var section in declarations)
                        if (!owners.Add(section.Key))
                            throw new FormatException($"Multiple owners for section '{section.Key}'.");
                CheckPackage(package, entry, data);
            }
            if (data != null && data.Any(pair => !owners.Contains(pair.Key)))
                throw new FormatException("Undeclared plugin state.");
            GamePluginCompatibility.Order(selected);
        }
    }

    private static void CheckPackage(GamePluginPackage package, JsonObject saved, JsonObject? data)
    {
        var profile = package.Profile;
        var expected = Describe([package])[package.Name]!;
        foreach (var field in new[] { "contract", "rules", "dependencies", "requires" })
            if (!JsonNode.DeepEquals(saved[field], expected[field]))
                throw new FormatException($"Incompatible {field} for module '{package.Name}'.");
        var sections = saved["sections"] as JsonObject
            ?? throw new FormatException($"Missing sections for '{package.Name}'.");
        foreach (var (key, value) in sections)
        {
            if (value?["required"]?.GetValue<bool>() is not bool required ||
                value["version"]?.GetValue<int>() is not int version || version < 1)
                throw new FormatException($"Invalid metadata for '{key}'.");
            if (profile.Sections.Any(section => section.Name == key))
            {
                if (required && data != null && data[key] == null) throw new FormatException($"Missing section '{key}'.");
                continue;
            }
            if (required || package.SnapshotSections.ContainsKey(key))
                throw new FormatException($"Unsupported section '{key}' for '{package.Name}'.");
            data?.Remove(key);
        }
        if (data == null) return;
        foreach (var schema in profile.Sections)
        {
            if (data[schema.Name] is { } value)
            {
                var version = sections[schema.Name]?["version"]?.GetValue<int>() ??
                    throw new FormatException($"Missing version for '{schema.Name}'.");
                data[schema.Name] = schema.Read(version, value);
            }
            else if (schema.Required) throw new FormatException($"Missing section '{schema.Name}'.");
        }
    }
}
