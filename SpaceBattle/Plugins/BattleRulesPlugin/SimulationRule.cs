using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

internal static class SimulationRule
{
    private const string Parameter = "Simulation.TicksPerRound";

    public static GamePluginRule Definition { get; } =
        new(Parameter, JsonSerializer.SerializeToElement(1), value => Read(value));

    public static int Resolve(IGamePluginServices services) =>
        Read(services.Resolve<JsonElement>(GamePluginRule.SettingsKey(Parameter)));

    private static int Read(JsonElement value) =>
        value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var count) && count > 0
            ? count : throw new ArgumentException($"{Parameter} must be a positive integer.");
}
