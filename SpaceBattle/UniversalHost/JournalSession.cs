using Platform.Contracts;

internal sealed class JournalSession(string instance, IInstanceMaintenance maintenance, IAsyncDisposable resources)
    : IServerSession
{
    public CancellationToken Stopping => CancellationToken.None;
    public IInstanceMaintenance ForInstance(string id) =>
        id == instance ? maintenance : throw new KeyNotFoundException(id);
    public ValueTask DisposeAsync() => resources.DisposeAsync();
}
