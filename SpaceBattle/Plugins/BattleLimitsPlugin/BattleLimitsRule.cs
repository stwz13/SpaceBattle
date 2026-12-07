using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

public sealed class BattleLimitsRule : GameClassParameter<BattleLimits>
{
    public const string Parameter = "Battle.Limits";
    internal static RuleParameterSchema Schema { get; } = RuleParameterSchema.Object("Лимиты боя",
        new Dictionary<string, RuleParameterSchema>
        {
            ["battleRounds"] = Limit("Длительность боя", "раундов"),
            ["projectileRounds"] = Limit("Время жизни снаряда", "раундов"),
            ["battleSeconds"] = Limit("Длительность боя", "с"),
            ["projectileSeconds"] = Limit("Время жизни снаряда", "с")
        }) with { IgnoreFieldCase = true, Description = "Укажите оба лимита в раундах или оба лимита в секундах." };

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow
    };

    public BattleLimitsRule() : base(Parameter, Read, _ => { }) { }

    internal static BattleLimits Read(JsonElement value)
    {
        Schema.Validate(value, Parameter);
        return ReadValidated(value);
    }

    internal static BattleLimits ReadValidated(JsonElement value)
    {
        var limits = value.Deserialize<LimitInput>(Json) ?? throw new JsonException("Expected battle limits.");
        if (limits is { BattleRounds: { } battle, ProjectileRounds: { } projectile, BattleSeconds: null, ProjectileSeconds: null })
            return new BattleLimits(battle, projectile) { RoundBased = true };
        if (limits is { BattleSeconds: { } battleSeconds, ProjectileSeconds: { } projectileSeconds, BattleRounds: null, ProjectileRounds: null })
            return new BattleLimits(battleSeconds, projectileSeconds);
        throw new ArgumentException("Battle.Limits requires battleRounds and projectileRounds, or both legacy seconds fields.");
    }

    private static RuleParameterSchema Limit(string label, string unit) => RuleParameterSchema.Integer(label, minimum: 1)
        with { Unit = unit, Nullable = true, AcceptIntegerStrings = true };

    private sealed record LimitInput(int? BattleSeconds, int? ProjectileSeconds, int? BattleRounds, int? ProjectileRounds);
}
