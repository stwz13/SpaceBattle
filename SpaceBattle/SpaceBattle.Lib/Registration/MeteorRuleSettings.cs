using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

public sealed record MeteorRuleSettings(int IntervalSeconds, int Speed, int MaxActive);
