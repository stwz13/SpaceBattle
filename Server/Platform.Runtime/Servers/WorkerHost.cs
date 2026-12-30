using Platform.Contracts;

namespace Platform.Runtime;

public sealed class WorkerHost : IWorkerHost, IWorkerCapacity, IAsyncDisposable, ICommandReceiver
{
    private readonly object _lifecycle = new();
    private readonly WorkerRuntime _runtime;
    public WorkerSettings Settings => _runtime.Settings;
    public IWorkPool Workers => _runtime.Workers;

    public WorkerHost(int threads, int capacity, int replicas)
        : this(new WorkerHostBuilder(threads, capacity, replicas).Compose) { }

    internal WorkerHost(Func<ICommandReceiver, WorkerRuntime> compose)
    {
        ArgumentNullException.ThrowIfNull(compose);
        _runtime = compose(this);
        _runtime.Server.Start();
    }

    public int AddWorker() => _runtime.Placement.Grow(() =>
    {
        _runtime.Server.AddThread();
        return _runtime.Server.ThreadCount;
    });

    public async Task<int> RemoveWorker(string id)
    {
        await _runtime.Server.RemoveThread(id, _ => Rebalance()).ConfigureAwait(false);
        return _runtime.Server.ThreadCount;
    }

    public Task Rebalance() => _runtime.Placement.Rebalance();

    public IApplicationBinding Attach(IExceptionHandler errors)
    {
        lock (_lifecycle)
        {
            if (!_runtime.Server.IsRunning) throw new InvalidOperationException("The server is not running.");
            return _runtime.Bind(errors);
        }
    }

    void ICommandReceiver.Receive(ICommand command) => command.Execute();

    public ValueTask DisposeAsync()
    {
        lock (_lifecycle) return new(_runtime.Server.SoftStop());
    }
}
