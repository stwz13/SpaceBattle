namespace SpaceBattle.Lib;

internal sealed class BattleExecutionProgress(IBattleProgressTracker tracker, bool restoredFailure) : IBattleExecutionProgress
{
    private BattleProgress? _failure;
    public bool Failed => restoredFailure || _failure is not null;
    public BattleProgress Current => _failure ?? tracker.Current;
    public bool IsInProgress => Current is { HasStarted: true, IsFinished: false };
    public BattleOutcome Outcome => BattleOutcome.From(Current, Failed);

    public void Observe(IEnumerable<IGameItem> ships)
    {
        if (_failure is null)
            tracker.Observe(ships);
    }

    public void Fail() => _failure = new BattleProgress(Current.HasStarted, true, null);
}
