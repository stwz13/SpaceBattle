using System.Collections.Concurrent;

namespace Platform.Runtime;

internal sealed class WorkerPlacement : IWorkerPlacement
{
    private readonly ConcurrentDictionary<IPlacementSession, Func<IPlacementLease>> _sessions = new();

    public void Register(IPlacementSession session, Func<IPlacementLease> acquire)
    {
        if (!_sessions.TryAdd(session, acquire))
            throw new InvalidOperationException("Placement already registered.");
        _ = session.Completion.ContinueWith(task => _sessions.TryRemove(session, out _),
            CancellationToken.None, TaskContinuationOptions.ExecuteSynchronously, TaskScheduler.Default);
    }

    public int Grow(Func<int> addWorker)
    {
        var leases = new Stack<IPlacementLease>();
        try
        {
            Acquire(leases);
            return addWorker();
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
