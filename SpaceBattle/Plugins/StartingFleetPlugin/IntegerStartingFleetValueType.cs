using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

internal sealed partial class IntegerStartingFleetValueType : IStartingFleetValueType
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false
    };

    public string Tag => "int";

    public object Read(JsonElement value, JsonElement constraint)
    {
        var limits = constraint.Deserialize<Bounds>(Json);
        if (limits is null || limits.Min < 0 || limits.Min > limits.Max ||
            value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number) ||
            number < limits.Min || number > limits.Max)
            throw new ArgumentException("An initial integer is outside the allowed range.");
        return number;
    }
}
