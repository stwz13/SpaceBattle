using System.Text.Json;

namespace SpaceBattle.Lib;

internal sealed class PluginRulesStep(GameActionRules? rules) : IGamePluginBuildStep
{
    public void Apply(IReadOnlyList<GamePluginPackage> packages)
    {
        var components = packages.SelectMany(package => package.RuleComponents).ToArray();
        IoCRegistrar.Register(GamePluginRule.ComponentsKey, _ => components);
        var parameters = rules?.Parameters;
        foreach (var rule in packages.SelectMany(package => package.Rules))
        {
            var value = parameters is not null && parameters.TryGetValue(rule.Name, out var configured)
                ? configured : rule.Defaults;
            if (value.ValueKind != JsonValueKind.Undefined) rule.Validate(value);
            IoCRegistrar.Register(GamePluginRule.SettingsKey(rule.Name), _ => value);
        }
    }
}
