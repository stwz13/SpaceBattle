namespace SpaceBattle.Lib;

internal sealed class ArchiveBattleExecution(IBattleExecutionPolicy inner, IBattleCompletion completion, ILog log) : IBattleExecutionPolicy
{
    private readonly IBattleExecutionPolicy _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IBattleCompletion _completion = completion ?? throw new ArgumentNullException(nameof(completion));
    private readonly ILog _log = log ?? throw new ArgumentNullException(nameof(log));

    public ICommandReceiver Protect(ICommandReceiver receiver, string gameId, BattleOperation operation, Action onFailure)
    {
        ArgumentNullException.ThrowIfNull(receiver);
        var action = operation == BattleOperation.Tick ? ErrorAction.StopGame : ErrorAction.Skip;
        var recovery = new BattleOperationRecovery(gameId, _log, action, onFailure);
        var next = _inner.Protect(receiver, gameId, operation, onFailure);
        return new CommandReceiver(command => next.Receive(new ErrorPolicyCommand(command.Execute, recovery)));
    }

    public void Complete(IManagedGameHost host, BattleOutcome outcome)
    {
        _inner.Complete(host, outcome);
        _completion.Schedule(host, outcome);
    }
}
