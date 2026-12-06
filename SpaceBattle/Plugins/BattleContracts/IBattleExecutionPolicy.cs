namespace SpaceBattle.Lib;

public interface IBattleExecutionPolicy
{
    void Complete(IManagedGameHost host, BattleOutcome outcome);
}
