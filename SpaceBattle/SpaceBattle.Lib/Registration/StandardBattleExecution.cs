namespace SpaceBattle.Lib;

internal sealed class StandardBattleExecution : IBattleExecutionPolicy
{
    public ICommandReceiver Protect(ICommandReceiver receiver, string gameId, BattleOperation operation, Action onFailure) => receiver;
    public void Complete(IManagedGameHost host, BattleOutcome outcome) { }
}
