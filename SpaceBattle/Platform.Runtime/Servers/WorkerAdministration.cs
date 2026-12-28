namespace Platform.Runtime;

/// <summary>Topology operations for the owner of a server. Applications only supply placement leases.</summary>
public sealed class WorkerAdministration(IServer server, Func<IPlacementLease> acquire)
{
    private readonly IServer _server = server ?? throw new ArgumentNullException(nameof(server));
    private readonly Func<IPlacementLease> _acquire = acquire ?? throw new ArgumentNullException(nameof(acquire));

    public async Task<IServerThread> AddThread()
    {
        using var lease = _acquire();
        var thread = _server.AddThread();
        await lease.Rebalance().ConfigureAwait(false);
        return thread;
    }

    public async Task Rebalance()
    {
        using var lease = _acquire();
        await lease.Rebalance().ConfigureAwait(false);
    }

    public async Task RemoveThread(string id)
    {
        using var lease = _acquire();
        await _server.RemoveThread(id, _ => lease.Rebalance()).ConfigureAwait(false);
    }
}
