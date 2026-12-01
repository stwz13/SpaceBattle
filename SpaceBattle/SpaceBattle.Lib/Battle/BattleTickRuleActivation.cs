namespace SpaceBattle.Lib;

internal sealed class BattleTickRuleActivation(IGameScope scope, IEnumerable<IBattleTickRuleLifecycle> rules)
{
    private readonly IBattleTickRuleLifecycle[] _rules = rules.ToArray();
    private int _activeCount;

    public void Activate()
    {
        if (_activeCount != 0 || _rules.Length == 0) return;

        using var entered = scope.Enter();
        try
        {
            foreach (var rule in _rules)
            {
                _activeCount++;
                rule.Activate();
            }
        }
        catch (Exception activationError)
        {
            var failures = SuspendRules();
            if (failures.Count > 0)
                throw new AggregateException("Battle rule activation and suspension failed.", [activationError, .. failures]);
            throw;
        }
    }

    public void Suspend()
    {
        if (_activeCount == 0) return;

        using var entered = scope.Enter();
        var failures = SuspendRules();
        if (failures.Count > 0) throw new AggregateException("Battle rule suspension failed.", failures);
    }

    private List<Exception> SuspendRules()
    {
        var active = _activeCount;
        _activeCount = 0;
        var failures = new List<Exception>();
        foreach (var rule in _rules.Take(active).Reverse())
        {
            try { rule.Suspend(); }
            catch (Exception error) { failures.Add(error); }
        }
        return failures;
    }
}
