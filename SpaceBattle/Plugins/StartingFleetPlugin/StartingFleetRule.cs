using System.Text.Json;

namespace SpaceBattle.Lib;

internal static class StartingFleetRule
{
    public const string Name = "Fleet.Starting";
    private static readonly JsonElement Defaults = JsonSerializer.SerializeToElement<object?>(null);

    public static GamePluginRule Create(IStartingFleetPlanner planner)
    {
        if (planner is not IComposedStartingFleetPlanner composed)
            return new GamePluginRule(Name, Defaults, value => Validate(planner, value));

        return new GamePluginRule(Name, Schema(RuleParameterSchema.Json("Начальные свойства")), Defaults,
            validateComposed: (value, context) => Validate(composed.For(context), value),
            describe: (context, value) =>
                Schema(RuleParameterSchema.Object("Начальные свойства", composed.DescribeInitial(value, context))));
    }

    private static void Validate(IStartingFleetPlanner planner, JsonElement value)
    {
        if (value.ValueKind != JsonValueKind.Null) planner.Validate(value);
    }

    internal static IStartingFleetPlanner For(IStartingFleetPlanner planner, GamePluginRuleContext context) =>
        planner is IComposedStartingFleetPlanner composed ? composed.For(context) : planner;

    private static RuleParameterSchema Schema(RuleParameterSchema initial) => RuleParameterSchema.Object("Стартовый флот",
        new Dictionary<string, RuleParameterSchema>
        {
            ["fleets"] = RuleParameterSchema.Json("Состав флота") with { Required = true },
            ["initial"] = initial with { Nullable = true }
        }) with { Nullable = true };
}
