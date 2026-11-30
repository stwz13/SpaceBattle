namespace SpaceBattle.Lib;

public interface IBattleExecutionPolicy
{
    ICommandReceiver Protect(ICommandReceiver receiver, string gameId, BattleOperation operation, Action onFailure);
    void Complete(IManagedGameHost host, BattleOutcome outcome);
}
