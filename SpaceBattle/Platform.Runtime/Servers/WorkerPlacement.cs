using System.Collections.Concurrent;

namespace Platform.Runtime;

internal sealed class WorkerPlacement
{
    private readonly ConcurrentDictionary<WorkLifetime, Func<IPlacementLease>> _sessions = new();

    public void Register(WorkLifetime lifetime, Func<IPlacementLease> acquire)
    {
        if (!_sessions.TryAdd(lifetime, acquire))
            throw new InvalidOperationException("Placement already registered.");
        _ = lifetime.Completion.ContinueWith(task => _sessions.TryRemove(lifetime, out _),
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    public int Grow(IServer server)
    {
        var leases = new Stack<IPlacementLease>();
        try
        {
            Acquire(leases);
            server.AddThread();
            return server.ThreadCount;
        }
        finally { Release(leases); }
    }

    public async Task Rebalance()
    {
        var leases = new Stack<IPlacementLease>();
        try
        {
            Acquire(leases);
            foreach (var lease in leases) await lease.Rebalance().ConfigureAwait(false);
        }
        finally { Release(leases); }
    }

    private void Acquire(Stack<IPlacementLease> leases)
    {
        foreach (var session in _sessions.Where(pair => pair.Key.IsRunning))
            leases.Push(session.Value());
    }

    private static void Release(Stack<IPlacementLease> leases)
    {
        while (leases.TryPop(out var lease)) lease.Dispose();
    }
}
