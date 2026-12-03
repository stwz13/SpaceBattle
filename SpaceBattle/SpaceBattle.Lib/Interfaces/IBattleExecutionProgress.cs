namespace SpaceBattle.Lib;

public interface IBattleExecutionProgress : IBattleProgressTracker, IBattleFailureState
{
    BattleOutcome Outcome { get; }
    void Fail();
}
