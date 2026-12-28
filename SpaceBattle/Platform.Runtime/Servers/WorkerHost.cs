using Platform.Contracts;

namespace Platform.Runtime;

public sealed class WorkerHost : IWorkerHost, IWorkerCapacity, IAsyncDisposable, ICommandReceiver
{
    private readonly WorkerPlacement _placement = new();
    private readonly IServer _server;
    private readonly IConsistentHashRing<IServerThread> _routes;
    private readonly WorkerFactories _factories;
    private readonly Func<ICommandQueue> _inbox;
    public WorkerSettings Settings { get; }
    public IWorkPool Workers { get; }

    public WorkerHost(int threads, int capacity, int replicas)
        : this(new WorkerSettings(threads, capacity, replicas), size => new BlockingCommandQueue(size), new WorkerFactories()) { }

    internal WorkerHost(WorkerSettings settings, Func<int, ICommandQueue> inbox, WorkerFactories factories)
    {
        Settings = settings;
        var (threads, capacity, replicas, _) = settings;
        ArgumentOutOfRangeException.ThrowIfLessThan(capacity, 1);
        _factories = factories;
        _inbox = () => inbox(capacity);
        _routes = new ConsistentHashRing<IServerThread>(new FnvHashFunction(), replicas);
        var topology = factories.ThreadTopology is { } topologyFactory
            ? topologyFactory.Create(_routes, CreateWorker)
            : new ServerThreadTopology(_routes, CreateWorker);
        var errors = new ExceptionFactory();
        ICommand Stop(IServerThread worker) => new SoftStopCommand(worker, errors);
        _server = new Server(topology, Stop, worker => new HardStopCommand(worker, errors),
            factories.ThreadRemoval ?? new ServerThreadRemovalService(Stop), threads);
        Workers = new ServerWorkPool(_routes, _server);
        _server.Start();
    }

    public int AddWorker() => _placement.Grow(_server);
    public async Task<int> RemoveWorker(string id)
    {
        await _server.RemoveThread(id, _ => _placement.Rebalance()).ConfigureAwait(false);
        return _server.ThreadCount;
    }

    public Task Rebalance() => _placement.Rebalance();

    public IApplicationBinding Attach(IExceptionHandler errors)
    {
        _server.EnsureRunning();
        var lifetime = new WorkLifetime();
        var targets = new ApplicationTargets(_server, _routes.Find, lifetime, new SafeThreadCommandReceiver(errors));
        return new ExecutionBinding(lifetime, targets, targets.Find, targets.StopTarget,
            acquire => _placement.Register(lifetime, acquire));
    }

    private IServerThread CreateWorker()
    {
        var inbox = new FairInbox(_inbox(), Settings.Capacity);
        var scheduler = _factories.ThreadSchedulers is { } create ? create() : new QueueScheduler();
        return new ServerThread(inbox, new BlockingCommandQueue(), scheduler, new ExceptionFactory(),
            _factories.ThreadLoops is { } loops ? loops.Create(inbox, scheduler, this)
                : new ServerThreadLoop(inbox, scheduler, this));
    }

    void ICommandReceiver.Receive(ICommand command) => command.Execute();

    public ValueTask DisposeAsync() => new(_server.SoftStop());
}
