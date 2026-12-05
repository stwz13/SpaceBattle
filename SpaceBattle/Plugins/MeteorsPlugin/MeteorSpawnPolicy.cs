using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

internal sealed record MeteorSpawnPolicy(TimeSpan Interval, int Speed, int MaxActive, MeteorRegion Region);
