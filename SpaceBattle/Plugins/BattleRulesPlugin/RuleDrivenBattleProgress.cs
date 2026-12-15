namespace SpaceBattle.Lib;

internal sealed class RuleDrivenBattleProgress(IRestorableBattleProgressTracker tracker) : IRestorableBattleProgressTracker
{
    private readonly IRestorableBattleProgressTracker _tracker = tracker ?? throw new ArgumentNullException(nameof(tracker));
    private BattleProgress? _ruleOutcome;
    public BattleProgress Current => _ruleOutcome ?? _tracker.Current;

    public void Observe(IEnumerable<IGameItem> ships)
    {
        if (!Current.IsFinished) _tracker.Observe(ships);
    }

    public void Restore(BattleProgress progress)
    {
        ArgumentNullException.ThrowIfNull(progress);
        _tracker.Restore(progress);
        _ruleOutcome = progress.IsFinished ? progress : null;
    }

    public void Draw()
    {
        if (!Current.IsFinished) _ruleOutcome = new BattleProgress(true, true, null);
    }
}
