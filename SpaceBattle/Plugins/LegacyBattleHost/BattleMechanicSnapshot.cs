using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal static class BattleMechanicSnapshot
{
    internal const string ClockSection = "battleClock";

    public static JsonObject ReadLegacy(JsonObject actionRules)
    {
        var state = new JsonObject();
        CopySections("battleRules");
        CopySections("tickRules");
        if (state[BattleLimitsRule.Parameter] is JsonObject timing)
        {
            state[ClockSection] = timing["Elapsed"]?.DeepClone();
            state[BattleLimitsRule.Parameter] = timing["LaunchedAt"]?.DeepClone();
        }
        if (actionRules.Remove("tickRuleElapsed", out var elapsed))
            state[ClockSection] = elapsed;
        return state;

        void CopySections(string name)
        {
            if (!actionRules.Remove(name, out var data)) return;
            if (data is not JsonObject sections)
                throw new FormatException("Expected rule state for an active battle simulation.");
            foreach (var (key, value) in sections)
                state.Add(key, value?.DeepClone());
        }
    }
}
