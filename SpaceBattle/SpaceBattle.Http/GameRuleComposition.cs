using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static partial class GameRuleComposition
{
    public static AgreedGameStarter Configure(IEnumerable<RegisterIoCDependencyRuleCommand> extensions,
        IGameRuleInstallation parameters, IEnumerable<FleetContextOrder> orders,
        IEnumerable<ActionConfiguration> configurations, IGameRuleCompatibility? compatibility,
        Func<GameActionRules, GameRulePlan>? prepare = null)
    {
        new RegisterIoCDependencyMacroCommand().Execute();
        new RegisterIoCDependencyActionComposition().Execute();
        new RegisterIoCDependencyContextActionComposition().Execute();
        new RegisterIoCDependencyFleetOrders(orders).Execute();
        var actions = configurations.GroupBy(configuration => configuration.Name, StringComparer.Ordinal)
            .Select(group => group.Last()).ToArray();
        RegisterIoCDependencyActionConfigurations.FromEntries(actions).Execute();
        var modules = extensions.ToDictionary(extension => extension.Name, StringComparer.Ordinal);
        foreach (var step in actions.Where(action => action.Name != "Tick").SelectMany(action => action.ReadSteps())
            .Except(modules.Keys, StringComparer.Ordinal))
            RegisterIoCDependencyRuleCommand.FromExisting(step).Execute();
        foreach (var extension in modules.Values) extension.Execute();
        return GameRulesComposition.CreateStarter(parameters, compatibility, prepare);
    }
}
