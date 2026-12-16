namespace SpaceBattle.Lib;

public sealed partial class ManagedGameHost
{
    public Task<string> BeginTransfer(List<IMessage> buffer, int limit) => _transfer.Begin(buffer, limit);
    public void CommitTransfer(IGameArrival arrival, IRemoteServer remote) => _transfer.Commit(arrival, remote);
    public Task CancelTransfer() => _transfer.Cancel();

    public void Activate(IReadOnlyCollection<IMessage> messages) => _ = ActivateBuffered(messages);

    public Task ActivateAsync(IReadOnlyCollection<IMessage> messages) => ActivateBuffered(messages);

    // A failed activation may have already posted part of the frozen buffer.
    private int _postedDuringRecovery;

    private Task ResumeBuffered(IReadOnlyCollection<IMessage> messages) =>
        RunOnThread(_thread, () =>
        {
            foreach (var message in messages.Skip(_postedDuringRecovery))
            {
                _post(_runner, message).Execute();
                _postedDuringRecovery++;
            }
            ActivateCurrentGame();
            _postedDuringRecovery = 0;
        });

    private Task ActivateBuffered(IReadOnlyCollection<IMessage> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);
        RequireMutable();
        var commands = messages.Select(message => _post(_runner, message)).ToArray();
        return RunOnThread(_thread, () =>
        {
            Array.ForEach(commands, command => command.Execute());
            ActivateCurrentGame();
        });
    }
}
