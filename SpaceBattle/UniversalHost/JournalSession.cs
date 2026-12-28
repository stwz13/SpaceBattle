using Platform.Contracts;

internal sealed class JournalSession(string instance, IInstanceMaintenance maintenance, IAsyncDisposable resources,
    Func<Request, Task<Reply>> invoke) : IRequestSession
{
    public Task<Reply> Invoke(Request request) => invoke(request);
    public CancellationToken Stopping => CancellationToken.None;
    public IInstanceMaintenance ForInstance(string id) =>
        id == instance ? maintenance : throw new KeyNotFoundException(id);
    public ValueTask DisposeAsync() => resources.DisposeAsync();
}
