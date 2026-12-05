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
        new BattleLimitsMechanic(new BattleLimitsRule(), () => defaults).Configure(registration);
    }
}
