using Platform.Contracts;

namespace Platform.Runtime;

public sealed class WorkerHost : IWorkerHost, IAsyncDisposable, ICommandReceiver
{
    private readonly IServer _server;
    private readonly IConsistentHashRing<IServerThread> _routes;
    private readonly int _capacity;
    public IWorkPool Workers { get; }

    public WorkerHost(int threads, int capacity, int replicas)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _capacity = capacity;
        _routes = new ConsistentHashRing<IServerThread>(new FnvHashFunction(), replicas);
        _server = new Server(_routes, CreateWorker, worker => new StopWorker(worker.SoftStop),
            worker => new StopWorker(worker.HardStop), threads);
        Workers = new ServerWorkPool(_routes, _server);
        _server.Start();
    }

    public IApplicationBinding Attach(IExceptionHandler errors)
    {
        _server.EnsureRunning();
        var lifetime = new WorkLifetime();
        var targets = new ApplicationTargets(_server, _routes.Find, lifetime, new SafeThreadCommandReceiver(errors));
        return new ExecutionBinding(lifetime, targets, targets.Find, targets.StopTarget);
    }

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
