using System.Text.Json.Nodes;

namespace SpaceBattle.Plugins;

internal static class BattleRoundSnapshot
{
    public static JsonNode Save(BattleRounds rounds) => rounds.TicksPerRound == 1
        ? JsonValue.Create(rounds.Number)
        : new JsonObject { ["tick"] = rounds.Tick, ["ticksPerRound"] = rounds.TicksPerRound };

    public static void Restore(BattleRounds rounds, JsonNode data)
    {
        if (data is JsonValue legacy && rounds.TicksPerRound == 1 && legacy.TryGetValue<long>(out var number))
        {
            rounds.Restore(number);
            return;
        }
        if (data is not JsonObject saved ||
            saved["ticksPerRound"] is not JsonValue size || !size.TryGetValue<int>(out var count) ||
            count != rounds.TicksPerRound ||
            saved["tick"] is not JsonValue tick || !tick.TryGetValue<long>(out var value))
            throw new FormatException("Invalid battle round or incompatible ticks per round.");
        rounds.Restore(value);
    }
}
