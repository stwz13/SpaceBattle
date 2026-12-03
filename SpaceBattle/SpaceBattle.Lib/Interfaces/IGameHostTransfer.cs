namespace SpaceBattle.Lib;

public interface IGameHostTransfer
{
    bool TrySend(IMessage message);
    Task<string> Begin(List<IMessage> buffer, int limit);
    void Commit(IGameArrival arrival, IRemoteServer remote);
    Task Cancel();
    IReadOnlyCollection<IMessage> Buffered { get; }
    void CompleteRelocation();

    void CompleteRelocation(Action<IReadOnlyCollection<IMessage>> activate)
    {
        activate(Buffered);
        CompleteRelocation();
    }

    async Task ConfirmRelocation(Func<IReadOnlyCollection<IMessage>, Task> activate, Action adoptPlacement)
    {
        await activate(Buffered).ConfigureAwait(false);
        adoptPlacement();
        CompleteRelocation();
    }
}
