using System.Text.Json;
using System.Text.Json.Serialization;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class BattleLimitsPlugin : IGamePlugin
{
    private static readonly JsonSerializerOptions SettingsJson = new(JsonSerializerDefaults.Web)
    {
        UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow,
    };

    public void Configure(IGamePluginRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        var defaults = registration.ServerSettings.ValueKind == JsonValueKind.Undefined
            ? new BattleLimits(600, 30)
            : registration.ServerSettings.Deserialize<BattleLimits>(SettingsJson)
                ?? throw new ArgumentException("Expected battle limits settings.");
        var parameter = new BattleLimitsRule();
        registration.RequireDependency(BattleMechanicDependencies.ProjectileLifecycle);
        registration.RequireDependency(BattleMechanicDependencies.Clock.Key);
        registration.RegisterRuleParameter(new GamePluginRule(parameter.Name,
            JsonSerializer.SerializeToElement(defaults, SettingsJson), parameter.Validate));
        new BattleLimitsMechanic(parameter, () => defaults).Configure(registration);
    }
}
