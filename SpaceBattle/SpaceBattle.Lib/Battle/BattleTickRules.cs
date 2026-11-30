namespace SpaceBattle.Lib;

internal sealed class BattleTickRules(IEnumerable<IBattleTickRule> rules, Func<TimeSpan> elapsed)
{
    private readonly IBattleTickRule[] _rules = rules.ToArray();

    public BattleTickRuleActivation CreateActivation(IGameScope scope) =>
        new(scope, _rules.OfType<IBattleTickRuleLifecycle>());

    public void Prepare(IReadOnlyCollection<IGameItem> items)
    {
        if (_rules.Length == 0) return;
        var time = elapsed();
        foreach (var rule in _rules) rule.Prepare(items, time);
    }

    public void Collide(WorldCollisionFrame frame)
    {
        foreach (var rule in _rules) rule.Collide(frame);
    }

    public void Complete(IReadOnlyCollection<IGameItem> items)
    {
        foreach (var rule in _rules) rule.Complete(items);
    }
}
