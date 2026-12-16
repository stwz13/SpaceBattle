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
                new RegisterIoCDependencyFleetOrders(packages.SelectMany(package => package.Actions)
                    .Select(action => action.ContextOrder).OfType<FleetContextOrder>()).BindInterpreter();
                IoCRegistrar.Register(RegisterIoCDependencyGamePlugins.ActionPolicy, _ => (Func<string, bool>)available.Contains);
                new RegisterIoCDependencyFleetAccess(participants, available.ToArray()).Execute();
            }
        }
    }
}
