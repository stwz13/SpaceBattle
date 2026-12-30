using Platform.Contracts;

namespace Platform.Runtime;

public sealed class ServerWorkPool(IConsistentHashRing<IServerThread> routes, IServerThreadCatalog catalog) : IWorkPool
{
    private readonly IConsistentHashRing<IServerThread> _routes = routes ?? throw new ArgumentNullException(nameof(routes));
    private readonly IServerThreadCatalog _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));

    internal ServerWorkPool CreateLane() => new(_routes, _catalog);

    public async Task<T> Run<T>(string key, Func<T> operation, CancellationToken cancellation)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        ArgumentNullException.ThrowIfNull(operation);
        cancellation.ThrowIfCancellationRequested();
        var thread = _routes.Find(key);
        var lifetime = _catalog.Threads.FirstOrDefault(entry => ReferenceEquals(entry.Thread, thread)).Completion;
        if (lifetime is null || lifetime.IsCompleted || thread.IsStopping)
            throw new InvalidOperationException("Worker unavailable.");
        var work = new WorkerCall<T>(operation, cancellation, this);
        if (!thread.TryAdd(work)) throw new Rejection(Failure.Overloaded);
        await Task.WhenAny(work.Result, lifetime).ConfigureAwait(false);
        if (!work.Result.IsCompleted) throw new InvalidOperationException("Worker stopped before dispatch.");
        return await work.Result.ConfigureAwait(false);
    }
}
