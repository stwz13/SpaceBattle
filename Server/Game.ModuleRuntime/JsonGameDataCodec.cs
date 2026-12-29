using System.Text.Json;

namespace SpaceBattle.Modules;

public sealed class JsonGameDataCodec : IGameDataCodec
{
    public T Read<T>(string document) where T : notnull
    {
        try
        {
            return JsonSerializer.Deserialize<T>(document, JsonSerializerOptions.Web)
                ?? throw new FormatException("Missing game data.");
        }
        catch (JsonException error) { throw new FormatException("Invalid JSON game data.", error); }
    }

    public string Write<T>(T value) where T : notnull =>
        JsonSerializer.Serialize(value, JsonSerializerOptions.Web);
}
