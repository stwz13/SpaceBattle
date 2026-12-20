using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed class JsonGameInputReader : IGameInputFormatReader
{
    private static readonly IReadOnlyDictionary<JsonValueKind, Func<JsonElement, object?>> Readers =
        new Dictionary<JsonValueKind, Func<JsonElement, object?>>
        {
            [JsonValueKind.Object] = ReadObject,
            [JsonValueKind.Array] = value => value.EnumerateArray().Select(ReadValue).ToArray(),
            [JsonValueKind.String] = value => value.GetString(),
            [JsonValueKind.Number] = value => new GameInputNumber(value.GetRawText()),
            [JsonValueKind.True] = value => value.GetBoolean(),
            [JsonValueKind.False] = value => value.GetBoolean(),
        };

    public string Format => "json";

    public IReadOnlyDictionary<string, object?> Read(string content)
    {
        try
        {
            using var document = JsonDocument.Parse(content);
            return ReadValue(document.RootElement) as IReadOnlyDictionary<string, object?>
                ?? throw new FormatException("The input document must be an object.");
        }
        catch (JsonException error) { throw new FormatException("Invalid JSON game input.", error); }
    }

    private static object? ReadValue(JsonElement value) => Readers.GetValueOrDefault(value.ValueKind)?.Invoke(value);

    internal static IReadOnlyDictionary<string, object?> ReadObject(JsonElement value)
    {
        var fields = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var field in value.EnumerateObject())
        {
            if (fields.TryAdd(field.Name, ReadValue(field.Value))) continue;
            throw new JsonException($"Duplicate input field '{field.Name}'.");
        }
        return fields;
    }
}
