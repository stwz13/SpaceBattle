namespace SpaceBattle.Lib;

internal sealed class BattleRuleLifecycleAdapter(BattleRuleHooks rule, Func<BattleProgress> progress) : IBattleTickRuleLifecycle
{
    public void Activate() => rule.Activate?.Invoke(progress());
    public void Suspend() => rule.Suspend?.Invoke();
}
