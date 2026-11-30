using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

public sealed class MeteorRule : GameClassParameter<MeteorRuleSettings>
{
    public MeteorRule(Func<MeteorFieldOptions?> options)
        : base(Parameter, value => Read(value, options), settings => Install(settings, options))
    {
        ArgumentNullException.ThrowIfNull(options);
    }

    internal const string Parameter = "Battle.Meteors";

    private static readonly JsonSerializerOptions Json = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
        AllowDuplicateProperties = false,
    };

    private static MeteorRuleSettings Read(JsonElement value, Func<MeteorFieldOptions?> options)
    {
        var settings = value.Deserialize<MeteorRuleSettings>(Json) ?? throw new ArgumentException("Expected meteor settings.");
        var region = Region(options);
        if (settings.IntervalSeconds < 1 || settings.Speed < 1 || settings.MaxActive < 1 || settings.MaxActive > region.MaxActive)
            throw new ArgumentException("Meteor interval, speed and count must be positive, and count must respect the server limit.");
        return settings;
    }

    private static MeteorRegion Region(Func<MeteorFieldOptions?> options) => options()?.Read()
        ?? throw new ArgumentException("The server does not configure a meteor field.");

    private static void Install(MeteorRuleSettings settings, Func<MeteorFieldOptions?> options)
    {
        var policy = new MeteorSpawnPolicy(TimeSpan.FromSeconds(settings.IntervalSeconds), settings.Speed, settings.MaxActive, Region(options));
        RegisterIoCDependencyMeteors.Install(policy);
    }
}
