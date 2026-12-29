using Platform.Contracts;

namespace Platform.Runtime;

public sealed class EmptySession(CancellationToken stopping) : IServerSession
{
    public CancellationToken Stopping => stopping;
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
