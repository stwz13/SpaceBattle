using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public sealed class PluginSectionSchema
{
    private readonly Dictionary<int, ISectionMigration> _steps;
    private readonly Func<JsonNode, bool> _valid;
    public string Name { get; }
    public int Version { get; }
    public bool Required { get; }

    public PluginSectionSchema(string name, int version, bool required, Func<JsonNode, bool> valid,
        params ISectionMigration[] migrations)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentOutOfRangeException.ThrowIfLessThan(version, 1);
        Name = name;
        Version = version;
        Required = required;
        _valid = valid ?? throw new ArgumentNullException(nameof(valid));
        // A step can only advance to its immediate successor.
        _steps = migrations.ToDictionary(step => step.From);
        if (_steps.Keys.Any(from => from < 1 || from >= version) ||
            (_steps.Count > 0 && version - _steps.Keys.Min() != _steps.Count))
            throw new ArgumentException($"Incomplete migration chain for '{name}'.");
    }

    public JsonNode Read(int version, JsonNode data)
    {
        if (version < 1 || version > Version || (version != Version && !_steps.ContainsKey(version)))
            throw new FormatException($"Unsupported section '{Name}' version {version}, expected {Version}.");
        var copy = data.DeepClone();
        foreach (var current in Enumerable.Range(version, Version - version))
            copy = _steps[current].Upgrade(copy) ?? throw new FormatException($"Missing migration result for '{Name}'.");
        if (!_valid(copy)) throw new FormatException($"Invalid section '{Name}' for version {Version}.");
        return copy.DeepClone();
    }
}
