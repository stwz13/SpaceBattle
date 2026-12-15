using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal sealed record MeteorSpawnPolicy(int Speed, int MaxActive, MeteorRegion Region);
