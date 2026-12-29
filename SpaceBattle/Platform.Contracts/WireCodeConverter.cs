using System.Text.Json;
using System.Text.Json.Serialization;

namespace Platform.Contracts;

public sealed class WireCodeConverter<T> : JsonConverter<T> where T : struct, IWireCode<T>
{
    public override T Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options) =>
        (T)reader.GetInt32();

    public override void Write(Utf8JsonWriter writer, T value, JsonSerializerOptions options) =>
        writer.WriteNumberValue(value.Code);
}
