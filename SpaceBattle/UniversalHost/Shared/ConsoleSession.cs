using Platform.Contracts;

internal sealed class ConsoleSession : IServerSession
{
    public CancellationToken Stopping => CancellationToken.None;
    public IInstanceMaintenance ForInstance(string id) => throw new KeyNotFoundException(id);
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
