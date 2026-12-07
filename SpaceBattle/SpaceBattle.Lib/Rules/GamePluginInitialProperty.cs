using System.Text.Json;

namespace SpaceBattle.Lib;

/// <summary>Lets a player override an existing starting property of the given kinds.</summary>
public sealed class GamePluginInitialProperty
{
    public GamePluginInitialProperty(string name, IEnumerable<string> kinds, RuleParameterSchema schema)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(kinds);
        ArgumentNullException.ThrowIfNull(schema);
        if (name is "Id" or "Kind" or "Owner" or "Position" or "Direction" or "Destroyed")
            throw new ArgumentException($"'{name}' is managed by the server.", nameof(name));
        Kinds = Array.AsReadOnly(kinds.Distinct(StringComparer.Ordinal).ToArray());
        if (Kinds.Count == 0 || Kinds.Any(string.IsNullOrWhiteSpace))
            throw new ArgumentException("Expected applicable item kinds.", nameof(kinds));
        ValueTag = schema.Type switch
        {
            "integer" when !schema.AcceptIntegerStrings => "int",
            "boolean" => "bool",
            "enum" or "string" => "string",
            _ => throw new ArgumentException("Expected an integer, boolean, enum or string starting property.", nameof(schema))
        };
        if (schema.Nullable) throw new ArgumentException("A starting property must have a value.", nameof(schema));
        Name = name;
        Schema = schema;
    }

    public string Name { get; }
    public IReadOnlyList<string> Kinds { get; }
    public RuleParameterSchema Schema { get; }
    public string ValueTag { get; }

    public bool Matches(string? tag, JsonElement value) => tag == ValueTag && (ValueTag switch
    {
        "int" => value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out _),
        "bool" => value.ValueKind is JsonValueKind.False or JsonValueKind.True,
        _ => value.ValueKind == JsonValueKind.String
    });

    public object Read(JsonElement value, string path)
    {
        Schema.Validate(value, path);
        return ValueTag switch
        {
            "int" => value.GetInt32(),
            "bool" => value.GetBoolean(),
            _ => value.GetString()!
        };
    }
}
