using System.Text.Json;

namespace SpaceBattle.Lib;

public sealed class GameRulePreviewReader(Func<GameActionRules, GameRulePlan> prepare) : IGameRulePreviewReader
{
    private readonly Func<GameActionRules, GameRulePlan> _prepare = prepare ?? throw new ArgumentNullException(nameof(prepare));

    public GameRulePreview Read(GameRulesProposal proposal)
    {
        ArgumentNullException.ThrowIfNull(proposal);
        var plan = _prepare(proposal.Rules);
        var values = new Dictionary<string, JsonElement>(proposal.Rules.Parameters, StringComparer.Ordinal);
        var defaults = new List<string>();
        var declarations = plan.Packages.SelectMany(package => package.Rules).ToArray();
        foreach (var rule in declarations)
            if (rule.Defaults.ValueKind != JsonValueKind.Undefined && values.TryAdd(rule.Name, rule.Defaults))
                defaults.Add(rule.Name);

        return new GameRulePreview(proposal.Revision,
            plan.Packages.Select(package => package.Name).ToArray(),
            plan.AvailableActions.Order(StringComparer.Ordinal).ToDictionary(name => name, name => plan.Actions[name], StringComparer.Ordinal),
            values, declarations.Select(rule => rule.Name).Order(StringComparer.Ordinal).ToArray(),
            defaults.Order(StringComparer.Ordinal).ToArray(),
            plan.Packages.SelectMany(package => package.ItemKinds).Select(kind => kind.Name).Order(StringComparer.Ordinal).ToArray());
    }
}
