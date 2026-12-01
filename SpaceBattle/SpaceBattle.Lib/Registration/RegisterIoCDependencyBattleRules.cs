using App;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal sealed class RegisterIoCDependencyBattleRules(
    IReadOnlyDictionary<string, IBattleRuleFactory> factories) : ICommand
{
    public void Execute() =>
        IoCRegistrar.Register(BattleRuleDependencies.Restored, _ => new JsonObject());

    public BattleRuleSet Install(BattleRuleContext context)
    {
        var restored = Ioc.Resolve<JsonObject>(BattleRuleDependencies.Restored);
        if (restored.Any(entry => !factories.ContainsKey(entry.Key)))
            throw new FormatException("The battle snapshot requires an unregistered rule.");

        var rules = new BattleRuleSet(factories.ToDictionary(
            pair => pair.Key, pair => pair.Value.Create(context, restored[pair.Key]?.DeepClone()), StringComparer.Ordinal));
        IoCRegistrar.Register(BattleRuleDependencies.Save, _ => (Func<JsonObject>)rules.Save);
        return rules;
    }
}
