using System.Text.Json;
using System.Text.Json.Serialization;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class BattleLimitsPlugin : IVersionedGamePlugin
{
    public PluginProfile Profile { get; } = new(Rules: 2)
    {
        Sections = [new PluginSectionSchema("Battle.Limits", 2, true, data => data is System.Text.Json.Nodes.JsonObject values && values.All(pair => pair.Value is System.Text.Json.Nodes.JsonValue value && value.TryGetValue<long>(out var round) && round >= 0))]
    };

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
        registration.RequireDependency(BattleServices.Projectiles);
        registration.RequireDependency(BattleRoundDependencies.Rounds);
        registration.RegisterRuleParameter(new GamePluginRule(parameter.Name,
            JsonSerializer.SerializeToElement(defaults, SettingsJson), parameter.Validate));
        new BattleLimitsMechanic(parameter, () => defaults).Configure(registration);
    }
}
