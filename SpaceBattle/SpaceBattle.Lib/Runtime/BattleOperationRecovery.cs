namespace SpaceBattle.Lib;

internal sealed class BattleOperationRecovery(string gameId, ILog log, ErrorAction action, Action recover) : IErrorRecovery
{
    private readonly ILog _log = log ?? throw new ArgumentNullException(nameof(log));
    private readonly Action _recover = recover ?? throw new ArgumentNullException(nameof(recover));

    public void Execute(Action execute)
    {
        try { execute(); }
        catch (Exception error)
        {
            _log.Write(gameId, error, action, 0);
            _recover();
        }
    }
}
