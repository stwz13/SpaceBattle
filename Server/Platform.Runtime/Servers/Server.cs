namespace Platform.Runtime;

public class Server : IServer, IServerContext, IServerThreadMembership
{
    private readonly object _gate = new();
    private readonly IServerThreadTopology _topology;
    private readonly Func<IServerThread, ICommand> _softStop;
    private readonly Func<IServerThread, ICommand> _hardStop;
    private readonly IServerThreadRemovalExecutor _threadRemoval;
    private readonly int _initialThreads;
    private IServerState _state = CreatedServerState.Instance;

    public IReadOnlyList<(string Id, IServerThread Thread, Task? Completion)> Threads
    {
        get { lock (_gate) return _topology.Snapshot(); }
    }

    public Task RemoveThread(string id, Func<IServerThread, Task> evacuate) => _threadRemoval.Remove(this, id, evacuate);

    ServerThreadMember IServerThreadMembership.BeginRemoval(string id)
    {
        lock (_gate)
        {
            _state.EnsureRunning();
            return _topology.BeginRemoval(id);
        }
    }
    void IServerThreadMembership.RollbackRemoval(ServerThreadMember member)
    {
        lock (_gate) _topology.RollbackRemoval(member);
    }
    void IServerThreadMembership.CompleteRemoval(ServerThreadMember member)
    {
        lock (_gate) _topology.CompleteRemoval(member);
    }
    void IServerThreadMembership.EndRemoval() { lock (_gate) _topology.EndRemoval(); }

    public void StopThread(IServerThread thread) { lock (_gate) _topology.StopThread(thread); }

    public Server(IConsistentHashRing<IServerThread> ring, Func<IServerThread> createThread,
        Func<IServerThread, ICommand> softStop, Func<IServerThread, ICommand> hardStop,
        int threadCount, string prefix = "Thread")
        : this(new ServerThreadTopology(ring, createThread, prefix), softStop, hardStop,
            new ServerThreadRemovalService(softStop), threadCount) { }

    public Server(IServerThreadTopology topology, Func<IServerThread, ICommand> softStop,
        Func<IServerThread, ICommand> hardStop, IServerThreadRemovalExecutor threadRemoval, int threadCount)
    {
        ArgumentNullException.ThrowIfNull(topology);
        ArgumentNullException.ThrowIfNull(softStop);
        ArgumentNullException.ThrowIfNull(hardStop);
        ArgumentNullException.ThrowIfNull(threadRemoval);
        ArgumentOutOfRangeException.ThrowIfLessThan(threadCount, 1);
        _topology = topology;
        _softStop = softStop;
        _hardStop = hardStop;
        _initialThreads = threadCount;
        _threadRemoval = threadRemoval;
    }

    public bool IsRunning
    {
        get
        {
            lock (_gate)
            {
                return _state.IsRunning;
            }
        }
    }

    public int ThreadCount
    {
        get
        {
            lock (_gate)
            {
                return _topology.Count;
            }
        }
    }

    public void EnsureRunning()
    {
        lock (_gate)
        {
            _state.EnsureRunning();
        }
    }

    public void Start()
    {
        Exception failure;
        Task cleanupTask;
        lock (_gate)
        {
            try { _state.Start(this); return; }
            catch (Exception error) when (_state == CreatedServerState.Instance)
            {
                _state = ClosedServerState.Instance;
                failure = error;
                try { cleanupTask = _topology.AbortStartup(); }
                catch (Exception cleanup) { throw new AggregateException(error, cleanup); }
            }
        }
        try { cleanupTask.GetAwaiter().GetResult(); }
        catch (Exception cleanup) { throw new AggregateException(failure, cleanup); }
        System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(failure).Throw();
    }

    public IServerThread AddThread()
    {
        lock (_gate)
        {
            EnsureNoRemovalInProgress();
            return _state.AddThread(this);
        }
    }

    public Task SoftStop() => Stop(thread => thread.Add(_softStop(thread)));

    public Task HardStop() => Stop(thread => thread.Interrupt(_hardStop(thread)));

    private Task Stop(Action<IServerThread> send)
    {
        lock (_gate)
        {
            EnsureNoRemovalInProgress();
            return _state.Stop(this, send);
        }
    }

    void IServerContext.Become(IServerState state) => _state = state;

    void IServerContext.SpawnInitialThreads()
    {
        foreach (var _ in Enumerable.Range(0, _initialThreads))
        {
            _topology.Spawn();
        }
    }

    void IServerContext.RunThreads() => _topology.RunAll();
    IServerThread IServerContext.Spawn() => _topology.Spawn();
    IServerThread IServerContext.SpawnAndRun() => _topology.SpawnAndRun();
    Task IServerContext.Shutdown(Action<IServerThread> send) => _topology.Shutdown(send);

    private void EnsureNoRemovalInProgress()
    {
        if (_topology.RemovalInProgress)
            throw new InvalidOperationException("Thread removal is in progress.");
    }
}
