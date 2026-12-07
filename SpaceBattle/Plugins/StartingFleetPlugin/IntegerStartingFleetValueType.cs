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
        Describe("initial integer", constraint).Validate(value, "initial integer");
        return value.GetInt32();
    }

    internal static RuleParameterSchema Describe(string label, JsonElement constraint)
    {
        var limits = constraint.Deserialize<Bounds>(Json)
            ?? throw new ArgumentException("Expected bounds for an initial integer.");
        if (limits.Min < 0) throw new ArgumentException("An initial integer cannot have a negative lower bound.");
        return RuleParameterSchema.Integer(label, limits.Min, limits.Max);
    }
}
