using App;

namespace SpaceBattle.Lib;

public static class GameRulesComposition
{
    public static AgreedGameStarter CreateStarter(GameRuleParameterCatalog? parameters = null,
        IEnumerable<string>? contextOrders = null, BattleSimulationModule? simulation = null)
        => CreateStarter((IGameRuleInstallation)(parameters ?? GameRuleParameterCatalog.Standard), contextOrders, simulation);

    public static AgreedGameStarter CreateStarter(IGameRuleInstallation installation,
        IEnumerable<string>? contextOrders, BattleSimulationModule? simulation,
        Func<GameActionRules, GameRulePlan>? prepare = null)
    {
        ArgumentNullException.ThrowIfNull(installation);
        var orders = contextOrders?.ToArray() ?? [];
        GameActionRulesSnapshot.RegisterRestore(installation, orders, simulation);
        var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Current"));
        return new AgreedGameStarter(
            (IConfirmedGameStart lobby, GameActionRules rules) => ScopeExecution.InScope(scope, () =>
            {
                var plan = prepare?.Invoke(rules);
                var game = Ioc.Resolve<IManagedGame>(GameDependencies.Create, lobby.GameId);
                using (game.Scope.Enter())
                {
                    Install(rules, installation, (lobby as IFleetRoster)?.Participants, orders, simulation);
                    if (plan is not null && (rules.Plugins.Count > 0 || rules.AvailableActions is not null))
                        RegisterIoCDependencyGamePlugins.Apply(plan, running: false);
                }
                using (game.Scope.Enter()) installation.Initialize(rules.Parameters, (lobby as IFleetRoster)?.Participants ?? []);
                return game;
            }),
            Ioc.Resolve<IGameLifecycle>(RuntimeDependencies.Games));
    }

    internal static BattleMovementHistory? Install(GameActionRules rules, IGameRuleInstallation installation,
        IReadOnlyList<string>? participants, IReadOnlyCollection<string> contextOrders, BattleSimulationModule? simulation,
        BattleProgress? restored = null, SavedBattleMotion? motion = null)
    {
        var configurable = rules.Plugins.Count > 0 || rules.AvailableActions is not null;
        new RegisterIoCDependencyGameActionRules(configurable
            ? new GameActionRules(new Dictionary<string, string[]>(), rules.Parameters) : rules).Execute();
        RegisterIoCDependencyGamePlugins.SetConfiguration(rules, participants);
        installation.Install(rules.Parameters);
        if (participants is not null)
            new RegisterIoCDependencyFleetAccess(participants, rules.Actions.Keys.Concat(contextOrders).ToArray()).Execute();
        var battle = participants is { Count: 2 }
            ? simulation?.Install(participants, restored, motion ?? SavedBattleMotion.Empty) : null;
        GameActionRulesSnapshot.Enable(rules, participants, battle?.Progress, battle?.Progress, battle?.History);
        RegisterIoCDependencyGamePlugins.Current.InstallBuiltIns();
        return battle?.History;
    }
}
