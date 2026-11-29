using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

public sealed class BattleLimitsRule : GameClassParameter<BattleLimits>
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
    };

    public BattleLimitsRule() : base("Battle.Limits", Read,
        limits => IoCRegistrar.Register(BattleTimingDependencies.Policy, _ => new BattleTimePolicy(limits))) { }

    private static BattleLimits Read(JsonElement value) => value.Deserialize<BattleLimits>(Json)
        ?? throw new ArgumentException("Expected battle limits.");
}
