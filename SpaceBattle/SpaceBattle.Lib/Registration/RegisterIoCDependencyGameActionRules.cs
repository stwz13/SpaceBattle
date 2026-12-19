using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyGameActionRules(GameActionRules rules) : ICommand
{
    public void Execute()
    {
        ArgumentNullException.ThrowIfNull(rules);
        IoCRegistrar.Register(RegisterIoCDependencyRuleCommand.RuleValuesDependency, _ => rules.Parameters);
        var objectBindings = new GameObjectRuleBindings();
        IoCRegistrar.Register(GameObjectRuleBindings.Dependency, _ => objectBindings);
        RegisterActions(rules.Actions);
    }

    internal static void RegisterActions(IReadOnlyDictionary<string, IReadOnlyList<string>> actions,
        IReadOnlySet<string>? registeredSteps = null)
    {
        var configKeys = actions.Keys.Select(action => action + ".Config").ToHashSet(StringComparer.Ordinal);
        foreach (var step in actions.Values.SelectMany(steps => steps).Distinct(StringComparer.Ordinal))
            if (registeredSteps?.Contains(RegisterIoCDependencyRuleCommand.Key(step)) != true)
                RegisterIoCDependencyRuleCommand.Bind(step);
        foreach (var (action, steps) in actions)
        {
            var key = action + ".Config";
            var keys = steps.Select(RegisterIoCDependencyRuleCommand.Key).ToArray();
            IoCRegistrar.Register(key, _ => keys.ToArray());
            var alias = "Specs." + action;
            if (!configKeys.Contains(alias))
                IoCRegistrar.Register(alias, _ => Ioc.Resolve<string[]>(key));
        }
    }
}
