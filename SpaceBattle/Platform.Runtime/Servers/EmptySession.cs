using Platform.Contracts;

namespace Platform.Runtime;

public sealed class EmptySession(CancellationToken stopping) : IServerSession
{
    public CancellationToken Stopping => stopping;
    public IInstanceMaintenance ForInstance(string id) => throw new KeyNotFoundException(id);
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
