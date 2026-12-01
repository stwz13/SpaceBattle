using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public class ItemSerializer : IItemSerializer
{
    private readonly IValueCodec _codec;
    private readonly IItemSchema _schema;

    public ItemSerializer(IValueCodec codec, IItemSchema schema)
    {
        ArgumentNullException.ThrowIfNull(codec);
        ArgumentNullException.ThrowIfNull(schema);
        _codec = codec;
        _schema = schema;
    }

    internal Action<IGameItem, JsonObject> Enrich { get; set; } = (_, _) => { };

    public JsonObject Write(IGameItem item)
    {
        var snapshot = WriteRequired(item);
        Enrich(item, snapshot);
        return snapshot;
    }

    private JsonObject WriteRequired(IGameItem item)
    {
        ArgumentNullException.ThrowIfNull(item);
        var kind = (string)item.GetProperty(SerializationDependencies.KindProperty);
        return new JsonObject
        {
            ["id"] = (string)item.GetProperty(SerializationDependencies.IdProperty),
            ["kind"] = kind,
            ["properties"] = new JsonObject(WriteProperties(item, kind)),
        };
    }

    private IEnumerable<KeyValuePair<string, JsonNode?>> WriteProperties(IGameItem item, string kind)
    {
        var properties = _schema.PropertiesOf(kind)
            .GroupBy(member => member.EndsWith('?') ? member[..^1] : member, StringComparer.Ordinal);
        foreach (var property in properties)
        {
            object value;
            try { value = item.GetProperty(property.Key); }
            catch (KeyNotFoundException) when (property.All(member => member.EndsWith('?'))) { continue; }
            yield return KeyValuePair.Create(property.Key, (JsonNode?)_codec.Encode(value));
        }
    }

    public IReadOnlyCollection<KeyValuePair<string, object>> Read(JsonObject node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node["properties"]!.AsObject()
            .Select(pair => KeyValuePair.Create(pair.Key, _codec.Decode(pair.Value!)))
            .Append(KeyValuePair.Create(SerializationDependencies.IdProperty, (object)node["id"]!.GetValue<string>()))
            .Append(KeyValuePair.Create(SerializationDependencies.KindProperty, (object)node["kind"]!.GetValue<string>()))
            .ToArray();
    }
}
