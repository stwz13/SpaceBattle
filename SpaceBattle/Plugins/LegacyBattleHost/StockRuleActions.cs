using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class StockRuleActions
{
    // Multi-step stock operations such as movement and shooting have required gameplay effects.
    private static readonly IReadOnlyDictionary<string, bool> FixedSequences = new Dictionary<string, bool>(StringComparer.Ordinal)
    {
        ["Movement"] = true,
        ["StartMovement"] = true,
        ["StopMovement"] = true,
        ["Rotation"] = false,
        ["Shooting"] = true,
        ["Refuel"] = true,
    };

    internal static IEnumerable<GamePluginAction> Describe(IEnumerable<ActionConfiguration> configurations) =>
        configurations.Where(configuration => FixedSequences.ContainsKey(configuration.Name))
            .GroupBy(configuration => configuration.Name, StringComparer.Ordinal)
            .Select(group =>
            {
                var steps = group.Last().ReadSteps();
                return new GamePluginAction(group.Key, steps, steps, FixedSequences[group.Key]);
            });
}
