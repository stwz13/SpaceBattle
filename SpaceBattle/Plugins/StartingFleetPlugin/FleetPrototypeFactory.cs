using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public sealed class FleetPrototypeFactory : IFleetPrototypeFactory
{
    public IDictionary<string, object> Instantiate(string kind, IReadOnlyDictionary<string, JsonElement> properties, IValueCodec codec)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(kind);
        ArgumentNullException.ThrowIfNull(properties);
        ArgumentNullException.ThrowIfNull(codec);
        return properties.ToDictionary(pair => pair.Key, pair => codec.Decode(JsonNode.Parse(pair.Value.GetRawText())!),
            StringComparer.Ordinal);
    }
}
