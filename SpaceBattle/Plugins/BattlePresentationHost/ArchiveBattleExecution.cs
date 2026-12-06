namespace SpaceBattle.Lib;

internal sealed class ArchiveBattleExecution(IBattleExecutionPolicy inner, IBattleCompletion completion) : IBattleExecutionPolicy
{
    private readonly IBattleExecutionPolicy _inner = inner ?? throw new ArgumentNullException(nameof(inner));
    private readonly IBattleCompletion _completion = completion ?? throw new ArgumentNullException(nameof(completion));

    public void Complete(IManagedGameHost host, BattleOutcome outcome)
    {
        _inner.Complete(host, outcome);
        _completion.Schedule(host, outcome);
    }
}
