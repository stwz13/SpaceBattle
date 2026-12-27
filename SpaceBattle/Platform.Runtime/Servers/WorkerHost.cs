using Platform.Contracts;

namespace Platform.Runtime;

public sealed class WorkerHost : IWorkerHost, IAsyncDisposable, ICommandReceiver
{
    private readonly IServer _server;
    private readonly int _capacity;
    public IWorkPool Workers { get; }

    public WorkerHost(int threads, int capacity, int replicas)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _capacity = capacity;
        var routes = new ConsistentHashRing<IServerThread>(new FnvHashFunction(), replicas);
        _server = CreateServer(routes, CreateWorker, threads);
        Workers = new ServerWorkPool(routes, _server);
        _server.Start();
    }

    public IServer Attach(IExceptionHandler errors, IConsistentHashRing<IServerThread> routes)
    {
        ArgumentNullException.ThrowIfNull(errors);
        _server.EnsureRunning();
        var pool = _server.Threads;
        var index = 0;
        return CreateServer(routes, () => new SessionThread(pool[index++ % pool.Count].Thread, _capacity, errors),
            pool.Count);
    }

    private static IServer CreateServer(IConsistentHashRing<IServerThread> routes,
        Func<IServerThread> create, int count) => new Server(routes, create,
            thread => new StopWorker(thread.SoftStop), thread => new StopWorker(thread.HardStop), count);

    private IServerThread CreateWorker()
    {
        var inbox = new BlockingCommandQueue(_capacity);
        var scheduler = new QueueScheduler();
        return new ServerThread(inbox, new BlockingCommandQueue(), scheduler, new ExceptionFactory(),
            new ServerThreadLoop(inbox, scheduler, this));
    }

    void ICommandReceiver.Receive(ICommand command) => command.Execute();

    public ValueTask DisposeAsync() => new(_server.SoftStop());
}
