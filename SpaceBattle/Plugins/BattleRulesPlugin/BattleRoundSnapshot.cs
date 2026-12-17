using System.Text.Json.Nodes;

namespace SpaceBattle.Plugins;

internal static class BattleRoundSnapshot
{
    public static JsonNode Save(BattleRounds rounds) =>
        new JsonObject { ["tick"] = rounds.Tick, ["ticksPerRound"] = rounds.TicksPerRound };

    public static bool Valid(JsonNode data) => data is JsonObject { Count: 2 } saved &&
        saved["tick"] is JsonValue tick && tick.TryGetValue<long>(out var value) && value >= 0 &&
        saved["ticksPerRound"] is JsonValue size && size.TryGetValue<int>(out var count) && count > 0;

    public static void Restore(BattleRounds rounds, JsonNode data)
    {
        if (!Valid(data) || data["ticksPerRound"]!.GetValue<int>() != rounds.TicksPerRound)
            throw new FormatException("Invalid battle round or incompatible ticks per round.");
        rounds.Restore(data["tick"]!.GetValue<long>());
    }
}
