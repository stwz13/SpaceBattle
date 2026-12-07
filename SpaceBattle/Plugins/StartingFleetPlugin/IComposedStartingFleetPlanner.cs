using System.Text.Json;

namespace SpaceBattle.Lib;

public interface IComposedStartingFleetPlanner : IStartingFleetPlanner
{
    IStartingFleetPlanner For(GamePluginRuleContext context);
    IReadOnlyDictionary<string, RuleParameterSchema> DescribeInitial(JsonElement selection, GamePluginRuleContext context);
}
