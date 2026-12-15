using System.Text.Json.Serialization;

namespace SpaceBattle.Meteors;

internal sealed record MeteorFieldSnapshot(
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] TimeSpan? NextSpawn,
    long SpawnIndex, bool RoundBased = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] long? NextRound = null);
