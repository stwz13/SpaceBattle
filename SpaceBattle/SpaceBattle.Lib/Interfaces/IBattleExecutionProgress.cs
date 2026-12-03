namespace SpaceBattle.Lib;

public interface IBattleExecutionProgress : IBattleProgressTracker, IBattleFailureState
{
    bool IsInProgress => Current is { HasStarted: true, IsFinished: false };
    BattleOutcome Outcome { get; }
    void Fail();
}
