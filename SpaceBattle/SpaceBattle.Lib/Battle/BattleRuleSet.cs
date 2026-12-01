using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal sealed class BattleRuleSet(IReadOnlyDictionary<string, BattleRuleHooks> rules)
{
    private bool _active;

    public void Activate(BattleProgress progress)
    {
        _active = true;
        foreach (var rule in rules.Values)
            rule.Activate?.Invoke(progress);
    }

    public void Suspend()
    {
        if (!_active)
            return;

        _active = false;
        foreach (var rule in rules.Values)
            rule.Suspend?.Invoke();
    }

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
