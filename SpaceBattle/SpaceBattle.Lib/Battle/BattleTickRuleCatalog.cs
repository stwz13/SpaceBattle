using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal sealed partial class BattleTickRuleCatalog(JsonObject? restored)
{
    private readonly Dictionary<string, Func<BattleTickRuleContext, JsonNode?, RuleEntry>> _factories = new(StringComparer.Ordinal);

    public void Register(string name, Func<BattleTickRuleContext, JsonNode?, RuleEntry> factory) => _factories.Add(name, factory);

    public void ValidateRestoredRules()
    {
        if (restored is null) return;

        var missing = restored.Select(rule => rule.Key).Where(name => !_factories.ContainsKey(name)).ToArray();
        if (missing.Length > 0)
            throw new FormatException($"The snapshot requires unregistered battle tick rules: {string.Join(", ", missing)}.");
    }

    public IReadOnlyDictionary<string, RuleEntry> Create(BattleTickRuleContext context) => _factories.ToDictionary(
        entry => entry.Key, entry => entry.Value(context, restored?[entry.Key]), StringComparer.Ordinal);

    public static JsonObject? Save(IReadOnlyDictionary<string, RuleEntry> rules) => rules.Count == 0 ? null : new JsonObject(
        rules.Select(entry => KeyValuePair.Create(entry.Key, entry.Value.Save())));
}
