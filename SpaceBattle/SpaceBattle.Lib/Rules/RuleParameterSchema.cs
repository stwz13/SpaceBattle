using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

public sealed record RuleParameterSchema
{
    private RuleParameterSchema(string type, string label)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(label);
        Type = type;
        Label = label;
    }

    public string Type { get; }
    public string Label { get; }
    public string? Unit { get; init; }
    public string? Description { get; init; }
    public bool Required { get; init; }
    public bool Nullable { get; init; }
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public JsonElement DefaultValue { get; init; }
    public int? Minimum { get; private init; }
    public int? Maximum { get; private init; }
    public IReadOnlyDictionary<string, RuleParameterSchema>? Fields { get; private init; }
    public IReadOnlyList<RuleParameterChoice>? Choices { get; private init; }
    [JsonIgnore]
    public bool AllowOtherFields { get; init; }
    [JsonIgnore]
    public bool IgnoreFieldCase { get; init; }
    [JsonIgnore]
    public bool AcceptIntegerStrings { get; init; }

    public static RuleParameterSchema Boolean(string label) => new("boolean", label);
    public static RuleParameterSchema String(string label) => new("string", label);
    public static RuleParameterSchema Json(string label) => new("json", label);

    public static RuleParameterSchema Integer(string label, int? minimum = null, int? maximum = null)
    {
        if (minimum > maximum) throw new ArgumentException("Invalid integer bounds.");
        return new("integer", label) { Minimum = minimum, Maximum = maximum };
    }

    public static RuleParameterSchema Enum(string label, params RuleParameterChoice[] choices)
    {
        ArgumentNullException.ThrowIfNull(choices);
        if (choices.Length == 0 || choices.Select(choice => choice.Value).Distinct(StringComparer.Ordinal).Count() != choices.Length)
            throw new ArgumentException("Expected distinct enum choices.", nameof(choices));
        return new("enum", label) { Choices = Array.AsReadOnly(choices.ToArray()) };
    }

    public static RuleParameterSchema Object(string label, IReadOnlyDictionary<string, RuleParameterSchema> fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        return new("object", label) { Fields = new ReadOnlyDictionary<string, RuleParameterSchema>(
            new Dictionary<string, RuleParameterSchema>(fields, StringComparer.Ordinal)) };
    }

    public void Validate(JsonElement value, string path)
    {
        if (value.ValueKind == JsonValueKind.Undefined && Required)
            throw new ArgumentException($"'{path}' is required.");
        if (value.ValueKind == JsonValueKind.Undefined || value.ValueKind == JsonValueKind.Null && Nullable) return;
        switch (Type)
        {
            case "json": return;
            case "integer" when ReadInteger(value, out var number) && !(number < Minimum || number > Maximum): return;
            case "string" when value.ValueKind == JsonValueKind.String: return;
            case "boolean" when value.ValueKind is JsonValueKind.True or JsonValueKind.False: return;
            case "enum" when value.ValueKind == JsonValueKind.String && Choices!.Any(choice => choice.Value == value.GetString()): return;
            case "object" when value.ValueKind == JsonValueKind.Object:
                ValidateFields(value, path);
                return;
            default: throw new ArgumentException($"'{path}' is outside the allowed values for {Type}.");
        }
    }

    private bool ReadInteger(JsonElement value, out int number)
    {
        number = default;
        return value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out number)
            || AcceptIntegerStrings && value.ValueKind == JsonValueKind.String
                && int.TryParse(value.GetString(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out number);
    }

    private void ValidateFields(JsonElement value, string path)
    {
        var comparer = IgnoreFieldCase ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal;
        var values = new Dictionary<string, JsonElement>(comparer);
        foreach (var property in value.EnumerateObject()) values[property.Name] = property.Value;
        if (!AllowOtherFields && values.Keys.Except(Fields!.Keys, comparer).FirstOrDefault() is { } unknown)
            throw new ArgumentException($"'{path}.{unknown}' is not a recognized field.");
        foreach (var (name, schema) in Fields!) schema.Validate(values.GetValueOrDefault(name), $"{path}.{name}");
    }
}

public sealed record RuleParameterChoice(string Value, string Label);
