using System.Text.Json;

namespace SpaceBattle.Lib;

internal sealed record FleetSlotSettings(string Player, int Slot, Dictionary<string, JsonElement> Properties)
{
    internal static IReadOnlyDictionary<(string, int), Dictionary<string, object>> Read(
        FleetSlotSettings[]? entries, IReadOnlyDictionary<string, string[]> fleets,
        Func<string, Dictionary<string, JsonElement>, Dictionary<string, object>> decode)
    {
        var result = new Dictionary<(string, int), Dictionary<string, object>>();
        foreach (var entry in entries ?? [])
        {
            if (entry is null || string.IsNullOrWhiteSpace(entry.Player) ||
                !fleets.TryGetValue(entry.Player, out var fleet) || entry.Slot < 1 || entry.Slot > fleet.Length ||
                entry.Properties is not { Count: > 0 })
                throw new ArgumentException("Expected a fleet participant, a valid one-based slot and its properties.");
            var template = fleet[entry.Slot - 1];
            if (!result.TryAdd((entry.Player, entry.Slot), decode(template, entry.Properties)))
                throw new ArgumentException("Duplicate starting fleet slot.");
        }
        return result;
    }
}
