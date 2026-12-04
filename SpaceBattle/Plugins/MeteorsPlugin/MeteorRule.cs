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
        var settings = value.Deserialize<MeteorRuleSettings>(Json) ?? throw new ArgumentException("Expected meteor settings.");
        if (settings.IntervalSeconds < 1 || settings.Speed < 1 || settings.MaxActive < 1 || settings.MaxActive > region.MaxActive)
            throw new ArgumentException("Meteor interval, speed and count must be positive, and count must respect the server limit.");
        return settings;
    }
}
