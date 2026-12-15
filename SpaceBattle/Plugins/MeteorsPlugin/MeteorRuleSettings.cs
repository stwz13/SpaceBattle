using System.Text.Json;
using System.Text.Json.Serialization;

using SpaceBattle.Lib;

namespace SpaceBattle.Meteors;

public sealed record MeteorRuleSettings(int IntervalSeconds, int Speed, int MaxActive)
{
    internal int Interval => IntervalSeconds;
    internal bool RoundBased { get; init; }
}
