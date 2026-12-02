using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed class JsonGameInputReader : IGameInputFormatReader
{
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

    private static object? ReadValue(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Object => ReadObject(value),
        JsonValueKind.Array => value.EnumerateArray().Select(ReadValue).ToArray(),
        JsonValueKind.String => value.GetString(),
        JsonValueKind.Number => new GameInputNumber(value.GetRawText()),
        JsonValueKind.True => true,
        JsonValueKind.False => false,
        _ => null
    };

    internal static IReadOnlyDictionary<string, object?> ReadObject(JsonElement value)
    {
        var fields = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var field in value.EnumerateObject())
            if (!fields.TryAdd(field.Name, ReadValue(field.Value))) throw new JsonException($"Duplicate input field '{field.Name}'.");
        return fields;
    }
}
