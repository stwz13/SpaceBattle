using App;

namespace SpaceBattle.Lib;

public static class GameRulesComposition
{
    public static AgreedGameStarter CreateStarter(IGameRuleInstallation installation, Func<GameActionRules, GameRulePlan> prepare)
    {
        ArgumentNullException.ThrowIfNull(installation);
        ArgumentNullException.ThrowIfNull(prepare);
        GameActionRulesSnapshot.RegisterRestore(ConfigureRules);
        var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Current"));
        return new AgreedGameStarter(
            (IConfirmedGameStart lobby, GameActionRules rules) => ScopeExecution.InScope(scope, () =>
            {
                var plan = prepare(rules);
                var participants = (lobby as IGameParticipants)?.Participants ?? [];
                var game = Ioc.Resolve<IManagedGame>(GameDependencies.Create, lobby.GameId);
                using (game.Scope.Enter())
                {
                    ConfigureRules(rules, participants);
                    RegisterIoCDependencyGamePlugins.Apply(plan, running: false);
                }
                using (game.Scope.Enter())
                {
                    installation.Initialize(rules.Parameters, participants);
                    RegisterIoCDependencyGamePlugins.Current.Initialize();
                }
                return game;
            }),
            Ioc.Resolve<IGameLifecycle>(RuntimeDependencies.Games));

        void ConfigureRules(GameActionRules rules, IReadOnlyList<string> participants)
        {
            new RegisterIoCDependencyGameActionRules(new GameActionRules(new Dictionary<string, string[]>(), rules.Parameters)).Execute();
            RegisterIoCDependencyGamePlugins.SetConfiguration(rules, participants);
            installation.Install(rules.Parameters);
            GameActionRulesSnapshot.Enable(participants);
        }
    }
}
