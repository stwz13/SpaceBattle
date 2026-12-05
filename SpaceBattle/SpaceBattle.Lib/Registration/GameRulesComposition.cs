using App;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public static class GameRulesComposition
{
    public static AgreedGameStarter CreateStarter(GameRuleParameterCatalog? parameters = null) =>
        CreateStarter(parameters ?? GameRuleParameterCatalog.Empty, null);

    public static AgreedGameStarter CreateStarter(IGameRuleInstallation installation,
        IGameRuleCompatibility? compatibility, Func<GameActionRules, GameRulePlan>? prepare = null)
    {
        ArgumentNullException.ThrowIfNull(installation);
        GameActionRulesSnapshot.RegisterRestore((rules, participants, saved) => Install(rules, participants, saved),
            supportsHistoricalState: compatibility is not null);
        var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Current"));
        return new AgreedGameStarter(
            (IConfirmedGameStart lobby, GameActionRules rules) => ScopeExecution.InScope(scope, () =>
            {
                var participants = (lobby as IFleetRoster)?.Participants ?? [];
                var game = Ioc.Resolve<IManagedGame>(GameDependencies.Create, lobby.GameId);
                using (game.Scope.Enter()) Install(rules, participants, null);
                using (game.Scope.Enter())
                {
                    installation.Initialize(rules.Parameters, participants);
                    RegisterIoCDependencyGamePlugins.Current.Initialize();
                }
                return game;
            }),
            Ioc.Resolve<IGameLifecycle>(RuntimeDependencies.Games));

        void Install(GameActionRules rules, IReadOnlyList<string> participants, JsonObject? saved)
        {
            var configurable = rules.Plugins.Count > 0 || rules.AvailableActions is not null;
            var plan = configurable ? prepare?.Invoke(rules) : null;
            new RegisterIoCDependencyGameActionRules(configurable
                ? new GameActionRules(new Dictionary<string, string[]>(), rules.Parameters) : rules).Execute();
            RegisterIoCDependencyGamePlugins.SetConfiguration(rules, participants);
            installation.Install(rules.Parameters);
            if (participants.Count > 0)
                new RegisterIoCDependencyFleetAccess(participants, rules.Actions.Keys.Concat(compatibility?.Actions ?? []).ToArray()).Execute();
            var capture = plan?.ControlsTick == true ? null : compatibility?.Install(participants, saved);
            GameActionRulesSnapshot.Enable(participants, capture);
            RegisterIoCDependencyGamePlugins.Current.InstallBuiltIns();
            if (plan is not null && saved is null) RegisterIoCDependencyGamePlugins.Apply(plan, running: false);
        }
    }
}
