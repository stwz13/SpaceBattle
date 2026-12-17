namespace SpaceBattle.Lib;

internal sealed class PluginActionsStep(GameRulePlan? plan, IReadOnlyList<string> participants) : IGamePluginBuildStep
{
    public void Apply(IReadOnlyList<GamePluginPackage> packages)
    {
        if (plan is not null)
        {
            var steps = packages.SelectMany(package => package.CommandKeys).ToHashSet(StringComparer.Ordinal);
            foreach (var command in steps)
                RegisterIoCDependencyRuleCommand.FromExisting(command).Execute();
            RegisterIoCDependencyGameActionRules.RegisterActions(plan.Actions, steps);
            if (plan.AvailableActions is { } available)
            {
                IoCRegistrar.Register(RegisterIoCDependencyGamePlugins.ActionPolicy, _ => (Func<string, bool>)available.Contains);
                if (ScopeExecution.TryResolve<IReadOnlyList<IGameOrderModule>>(RegisterIoCDependencyGameOrders.Modules, out var modules))
                    foreach (var module in modules) module.Bind(packages, participants, available);
            }
        }
    }
}
