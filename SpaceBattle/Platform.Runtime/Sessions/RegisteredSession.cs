using Platform.Contracts;

namespace Platform.Runtime;

public sealed class RegisteredSession : IServerSession
{
    private readonly IServerSession _session;
    private readonly ResourceGroup _resources;
    private readonly CancellationTokenRegistration _shutdown;
    public CancellationToken Stopping { get; }

    public RegisteredSession(IServerSession session, ResourceGroup resources)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(resources);
        _session = session;
        _resources = resources;
        Stopping = session.Stopping;
        // The group caches completion and any failure. The host joins it on final disposal.
        _shutdown = Stopping.Register(() => { _ = _resources.DisposeAsync(); });
    }

    public T Capability<T>(string id) where T : class
    {
        Stopping.ThrowIfCancellationRequested();
        return _session.Capability<T>(id);
    }

    public IInstanceMaintenance ForInstance(string id)
    {
        Stopping.ThrowIfCancellationRequested();
        return _session.ForInstance(id);
    }

    public async ValueTask DisposeAsync()
    {
        await _shutdown.DisposeAsync();
        await _resources.DisposeAsync();
    }
}
