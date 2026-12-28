using Platform.Contracts;
using Platform.Runtime;

internal sealed class RegisteredSession(IServerSession session, ResourceGroup resources) : IServerSession
{
    public CancellationToken Stopping => session.Stopping;
    public IInstanceMaintenance ForInstance(string id) => session.ForInstance(id);
    public ValueTask DisposeAsync() => resources.DisposeAsync();
}
