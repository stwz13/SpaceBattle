using System.Runtime.CompilerServices;
using App;

namespace SpaceBattle.Lib;

internal sealed class GamePluginConfigurationBuilder : IGamePluginConfigurationBuilder
{
    private readonly GameScope _game;
    private readonly ConditionalWeakTable<GamePluginPackage.ServiceFactory, Lazy<object>> _shared = new();

    public GamePluginConfigurationBuilder(GameScope game)
    {
        ArgumentNullException.ThrowIfNull(game);
        _game = game;
    }

    public GamePluginConfiguration Build(GamePluginPackage[] packages, GameRulePlan? plan, IGamePluginServices services,
        GamePluginPackage[] active, GameActionRules? rules, IReadOnlyList<string> participants)
    {
        var ordered = GamePluginCompatibility.Order(packages);
        var macros = new GamePluginMacroComposition(ordered);
        var tick = ordered.Select(package => package.Tick).OfType<GamePluginPackage.GamePluginTick>().SingleOrDefault();
        var candidate = new GameScope(ScopeExecution.InScope(_game, () => Ioc.Resolve<object>("IoC.Scope.Create")));
        var sections = new PluginSnapshotStep();
        using (candidate.Enter())
        {
            var view = Array.AsReadOnly(ordered);
            var steps = RegisterIoCDependencyPluginBuildStep.Compose([
                new PluginCompatibilityStep(),
                sections,
                new PluginBindingsStep(services, _shared),
                new PluginAdaptersStep(services),
                new PluginMacrosStep(macros, tick, services),
                new PluginRequirementsStep(),
                new PluginActionsStep(plan, participants),
                new PluginRulesStep(plan?.Rules ?? rules),
                new PluginKindsStep(active)
            ]);
            foreach (var step in steps) step.Apply(view);
        }

        return new GamePluginConfiguration(candidate, ordered, plan, sections.Sections, tick,
            ordered.SelectMany(package => package.Lifecycles).ToArray());
    }
}
