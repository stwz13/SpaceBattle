namespace SpaceBattle.Lib;

public sealed partial class ManagedGameHost
{
    public Task<string> BeginTransfer(List<IMessage> buffer, int limit) => _transfer.Begin(buffer, limit);
    public void CommitTransfer(IGameArrival arrival, IRemoteServer remote) => _transfer.Commit(arrival, remote);
    public Task CancelTransfer() => _transfer.Cancel();

    public void Activate(IReadOnlyCollection<IMessage> messages) => _ = ActivateBuffered(messages);

    public Task ActivateAsync(IReadOnlyCollection<IMessage> messages) => ActivateBuffered(messages);

    private Task ActivateBuffered(IReadOnlyCollection<IMessage> messages)
    {
        ArgumentNullException.ThrowIfNull(messages);
        var commands = messages.Select(message => _post(_runner, message)).ToArray();
        return RunOnThread(_thread, () =>
        {
            Array.ForEach(commands, command => command.Execute());
            ActivateCurrentGame();
        });
    }
}
