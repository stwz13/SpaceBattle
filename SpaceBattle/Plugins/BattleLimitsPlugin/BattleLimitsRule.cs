using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

public sealed class BattleLimitsRule : GameClassParameter<BattleLimits>
{
    public const string Parameter = "Battle.Limits";
    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public BattleLimitsRule() : base(Parameter, Read, _ => { }) { }

    private static BattleLimits Read(JsonElement value) =>
        value.Deserialize<BattleLimits>(Json) ?? throw new JsonException("Expected battle limits.");
}
