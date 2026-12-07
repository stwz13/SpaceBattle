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
            : BattleLimitsRule.Read(registration.ServerSettings);
        var parameter = new BattleLimitsRule();
        registration.RequireDependency(BattleMechanicDependencies.ProjectileLifecycle);
        registration.RequireDependency(BattleMechanicDependencies.Clock.Key);
        registration.RequireDependency(BattleRoundDependencies.Rounds.Key);
        registration.RegisterRuleParameter(new GamePluginRule(parameter.Name, BattleLimitsRule.Schema,
            defaults.RoundBased
                ? JsonSerializer.SerializeToElement(new { battleRounds = defaults.BattleSeconds, projectileRounds = defaults.ProjectileSeconds })
                : JsonSerializer.SerializeToElement(defaults, SettingsJson), value => BattleLimitsRule.ReadValidated(value)));
        new BattleLimitsMechanic(parameter, () => defaults).Configure(registration);
    }
}
