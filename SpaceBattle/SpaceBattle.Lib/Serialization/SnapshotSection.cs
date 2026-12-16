using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

/// <summary>A module declares its current schema and reads all versions it supports.</summary>
public sealed class SnapshotSection
{
    internal const string Prefix = "$section:";
    private readonly string _key;
    private readonly int _version;
    private readonly bool _required;

    public SnapshotSection(string name, int version, bool required)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);
        _key = Prefix + name;
        _version = version;
        _required = required;
    }

    public void RegisterSave(Func<JsonNode> capture)
    {
        ArgumentNullException.ThrowIfNull(capture);
        RegisterIoCDependencyGameSnapshotExtension.RegisterSave(_key, () => new JsonObject
        {
            ["version"] = _version,
            ["required"] = _required,
            ["data"] = capture()?.DeepClone() ?? throw new FormatException($"Missing data for '{_key}'.")
        });
    }

    public void RegisterRestore(Func<int, JsonNode, ICommand> read)
    {
        ArgumentNullException.ThrowIfNull(read);
        RegisterIoCDependencyGameSnapshotExtension.RegisterRestore(_key, node =>
            read(node["version"]!.GetValue<int>(), node["data"]!));
    }

    internal static bool CanRead(KeyValuePair<string, JsonNode?> section, IReadOnlySet<string> registered)
    {
        if (!section.Key.StartsWith(Prefix, StringComparison.Ordinal)) return true;
        if (section.Value is not JsonObject envelope ||
            envelope["version"] is not JsonValue version || !version.TryGetValue<int>(out var number) || number < 1 ||
            envelope["required"] is not JsonValue flag || !flag.TryGetValue<bool>(out var required) ||
            envelope["data"] is null)
            throw new FormatException($"Invalid snapshot section '{section.Key}'.");
        if (registered.Contains(GameSnapshotExtensions.RestoreKey(section.Key))) return true;
        if (required) throw new FormatException($"Missing snapshot reader for '{section.Key}'.");
        return false;
    }
}
