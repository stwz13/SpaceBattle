using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

/// <summary>Adapts normalized input to existing JSON-based plug-in and message contracts.</summary>
public static class GameInputCompatibility
{
    private static readonly JsonSerializerOptions Json = new() { Converters = { new GameInputNumberJsonConverter() } };

    public static string WriteJson(IReadOnlyDictionary<string, object?> document) => JsonSerializer.Serialize(document, Json);

    public static GameActionRules ToRules(GameRulesInput rules) => new(rules.Actions,
        rules.Parameters.ToDictionary(field => field.Key, field => JsonSerializer.SerializeToElement(field.Value, Json), StringComparer.Ordinal), rules.Plugins, rules.AvailableActions);

    internal static JsonNode? ToNode(object? value) => JsonSerializer.SerializeToNode(value, Json);

    internal static IEnumerable<KeyValuePair<string, object>> DecodeProperties(GameItemInput item, IValueCodec codec) =>
        item.Properties.Select(field => KeyValuePair.Create(field.Key, codec.Decode(ToNode(field.Value)!)));
}
