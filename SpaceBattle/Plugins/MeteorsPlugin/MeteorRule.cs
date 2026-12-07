using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceBattle.Meteors;

internal static class MeteorRule
{
    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
    };

    public static MeteorRuleSettings Read(JsonElement value, MeteorRegion region)
    {
        var input = value.Deserialize<MeteorInput>(Json) ?? throw new ArgumentException("Expected meteor settings.");
        if (input.IntervalRounds.HasValue == input.IntervalSeconds.HasValue)
            throw new ArgumentException("Specify intervalRounds or intervalSeconds for meteor spawning.");
        var settings = new MeteorRuleSettings(input.IntervalRounds ?? input.IntervalSeconds!.Value, input.Speed, input.MaxActive)
        {
            RoundBased = input.IntervalRounds.HasValue
        };
        if (settings.IntervalSeconds < 1 || settings.Speed < 1 || settings.MaxActive < 1 || settings.MaxActive > region.MaxActive)
            throw new ArgumentException("Meteor interval, speed and count must be positive, and count must respect the server limit.");
        return settings;
    }

    private sealed record MeteorInput(int? IntervalSeconds, int? IntervalRounds, int Speed, int MaxActive);
}
