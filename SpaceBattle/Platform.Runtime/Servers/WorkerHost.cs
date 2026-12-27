using Platform.Contracts;

namespace Platform.Runtime;

public sealed class WorkerHost : IWorkerHost, IAsyncDisposable, IExceptionHandler
{
    private readonly IServer _server;
    private IExceptionHandler? _errors;
    public IWorkPool Workers { get; }
    public IConsistentHashRing<IServerThread> Routes { get; }

    public WorkerHost(int threads, int capacity, int replicas)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        Routes = new ConsistentHashRing<IServerThread>(new FnvHashFunction(), replicas);
        _server = new Server(Routes, () => new ServerThread(new BlockingCommandQueue(capacity),
            new BlockingCommandQueue(), new QueueScheduler(), this, new ExceptionFactory()),
            worker => new StopWorker(worker.SoftStop), worker => new StopWorker(worker.HardStop), threads);
        Workers = new ServerWorkPool(Routes, _server);
        _server.Start();
    }

    public IServer Attach(IExceptionHandler errors)
    {
        ArgumentNullException.ThrowIfNull(errors);
        _server.EnsureRunning();
        if (Interlocked.CompareExchange(ref _errors, errors, null) is not null)
            throw new InvalidOperationException("A transport is already attached.");
        return new ServerLease(_server);
    }

    void IExceptionHandler.Handle(ICommand command, Exception exception) =>
        (Volatile.Read(ref _errors) ?? throw new InvalidOperationException("Unhandled worker failure.", exception))
            .Handle(command, exception);

    public ValueTask DisposeAsync() => new(_server.SoftStop());
}
