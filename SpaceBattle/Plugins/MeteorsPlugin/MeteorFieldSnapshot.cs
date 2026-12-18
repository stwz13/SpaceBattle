using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace SpaceBattle.Meteors;

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
internal sealed record MeteorFieldSnapshot(long NextRound, long SpawnIndex)
{
    internal static bool Valid(JsonNode data) => data is JsonObject { Count: 2 } obj &&
        obj[nameof(NextRound)] is JsonValue next && next.TryGetValue<long>(out var round) && round >= 0 &&
        obj[nameof(SpawnIndex)] is JsonValue index && index.TryGetValue<long>(out var count) && count >= 0;
}
