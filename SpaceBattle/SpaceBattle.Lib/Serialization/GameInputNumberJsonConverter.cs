using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

internal sealed class GameInputNumberJsonConverter : JsonConverter<GameInputNumber>
{
    public override GameInputNumber Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        using var document = JsonDocument.ParseValue(ref reader);
        return new GameInputNumber(document.RootElement.GetRawText());
    }

    public override void Write(Utf8JsonWriter writer, GameInputNumber value, JsonSerializerOptions options) =>
        writer.WriteRawValue(value.Text);
}
