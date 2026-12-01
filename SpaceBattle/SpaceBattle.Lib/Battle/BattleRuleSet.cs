using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal sealed class BattleRuleSet(IReadOnlyDictionary<string, BattleRuleHooks> rules)
{
    public IEnumerable<IBattleTickRuleLifecycle> Lifecycles(Func<BattleProgress> progress) =>
        rules.Values.Where(rule => rule.Activate is not null || rule.Suspend is not null)
            .Select(rule => new BattleRuleLifecycleAdapter(rule, progress));

    public void BeforeMovement(IReadOnlyCollection<IGameItem> items)
    {
        foreach (var rule in rules.Values)
            rule.BeforeMovement?.Invoke(items);
    }

    public bool RequestsDraw() => rules.Values.Any(rule => rule.RequestsDraw?.Invoke() == true);

    public JsonObject Save()
    {
        var state = new JsonObject();
        foreach (var (name, rule) in rules)
        {
            if (rule.Save?.Invoke() is { } saved)
                state.Add(name, saved.DeepClone());
        }
        return state;
    }
}
