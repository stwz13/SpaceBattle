using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal sealed record MeteorFieldSnapshot(TimeSpan NextSpawn, long SpawnIndex, bool RoundBased = false);
