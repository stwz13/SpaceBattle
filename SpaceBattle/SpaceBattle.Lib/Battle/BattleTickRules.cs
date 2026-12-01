namespace SpaceBattle.Lib;

internal sealed class BattleTickRules(IEnumerable<IBattleTickRule> rules, Func<TimeSpan> elapsed, BattleClock? localClock)
{
    private readonly IBattleTickRule[] _rules = rules.ToArray();

    public BattleTickRuleActivation CreateActivation(IGameScope scope, IEnumerable<IBattleTickRuleLifecycle> additional) =>
        new(scope, _rules.OfType<IBattleTickRuleLifecycle>().Concat(additional));

    public void ResumeClock() => localClock?.Start();
    public void PauseClock() => localClock?.Pause();

    public void Prepare(IReadOnlyCollection<IGameItem> items)
    {
        if (_rules.Length == 0) return;
        ResumeClock();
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
