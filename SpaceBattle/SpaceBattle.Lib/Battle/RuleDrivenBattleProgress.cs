namespace SpaceBattle.Lib;

internal sealed class RuleDrivenBattleProgress(IBattleProgressTracker tracker) : IBattleProgressTracker
{
    private BattleProgress? _ruleOutcome;
    public BattleProgress Current => _ruleOutcome ?? tracker.Current;

    public void Observe(IEnumerable<IGameItem> ships)
    {
        if (_ruleOutcome is null)
            tracker.Observe(ships);
    }

    public void Draw() => _ruleOutcome = new BattleProgress(true, true, null);
}
