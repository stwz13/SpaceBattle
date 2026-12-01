using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public sealed class ItemKindDefinition
{
    private readonly IReadOnlyDictionary<string, ItemKindPropertyDefinition> _properties;
    private readonly IValueCodec _codec;
    private readonly Dictionary<string, Type> _defaultTypes = new(StringComparer.Ordinal);

    internal ItemKindDefinition(string kind, IReadOnlyDictionary<string, ItemKindPropertyDefinition> properties, IValueCodec codec)
    {
        Kind = kind;
        _properties = properties;
        _codec = codec;
        foreach (var (name, rule) in properties)
        {
            if (string.IsNullOrWhiteSpace(name) || name is SerializationDependencies.IdProperty or SerializationDependencies.KindProperty ||
                rule is null || (rule.Snapshot && !rule.Required && rule.Default is null))
                throw new FormatException($"Invalid field '{name}' in item kind '{kind}'.");
            if (rule.Default is { } initial)
            {
                var defaultValue = Decode(initial.GetRawText());
                Validate(name, defaultValue, rule.Minimum);
                _defaultTypes.Add(name, defaultValue.GetType());
            }
        }
        SnapshotProperties = Array.AsReadOnly(properties.Where(property => property.Value.Snapshot)
            .Select(property => property.Key).ToArray());
    }

    public string Kind { get; }
    public IReadOnlyList<string> SnapshotProperties { get; }

    internal IReadOnlyDictionary<string, object> Apply(IEnumerable<KeyValuePair<string, object>> properties)
    {
        var values = new Dictionary<string, object>(properties, StringComparer.Ordinal);
        foreach (var (name, rule) in _properties)
        {
            if (!values.TryGetValue(name, out var value) && rule.Default is { } initial)
            {
                value = Decode(initial.GetRawText());
                values.Add(name, value);
            }
            if (rule.Required && value is null)
                throw new ArgumentException($"Item kind '{Kind}' requires property '{name}'.");
            if (value is not null) Validate(name, value, rule.Minimum);
        }
        return values;
    }

    private object Decode(string json) => _codec.Decode(JsonNode.Parse(json)!);

    private void Validate(string name, object value, int? minimum)
    {
        if (_defaultTypes.TryGetValue(name, out var type) && !type.IsInstanceOfType(value))
            throw new ArgumentException($"Property '{name}' of item kind '{Kind}' must have type '{type.Name}'.");
        if (minimum is { } lower && (value is not int number || number < lower))
            throw new ArgumentException($"Property '{name}' of item kind '{Kind}' must be an integer of at least {lower}.");
    }
}
