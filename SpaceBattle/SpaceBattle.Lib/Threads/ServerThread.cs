namespace SpaceBattle.Lib;

public class ServerThread : IServerThread, ICommand
{
    private readonly ICommandProducer _inboxIn;
    private readonly ICommandConsumer _inboxOut;
    private readonly ICommandQueue _loop;
    private readonly IScheduler _scheduler;
    private readonly IExceptionFactory _exceptions;
    private readonly IServerThreadLoop _processing;
    private int _threadId;
    private int _started;
    private int _closing;
    public bool IsStopping => Volatile.Read(ref _closing) != 0;

    public ServerThread(ICommandQueue inbox, ICommandQueue loop, IScheduler scheduler,
        IExceptionHandler handler, IExceptionFactory exceptions)
        : this(inbox, loop, scheduler, exceptions, new ServerThreadLoop(inbox, scheduler, new SafeThreadCommandReceiver(handler))) { }

    public ServerThread(ICommandQueue inbox, ICommandQueue loop, IScheduler scheduler,
        IExceptionFactory exceptions, IServerThreadLoop processing)
    {
        ArgumentNullException.ThrowIfNull(inbox);
        ArgumentNullException.ThrowIfNull(loop);
        ArgumentNullException.ThrowIfNull(scheduler);
        ArgumentNullException.ThrowIfNull(exceptions);
        ArgumentNullException.ThrowIfNull(processing);
        _inboxIn = inbox;
        _inboxOut = inbox;
        _loop = loop;
        _scheduler = scheduler;
        _exceptions = exceptions;
        _processing = processing;
    }

    internal ServerThread(ICommandQueue inbox, ICommandQueue loop, IScheduler scheduler,
        IExceptionFactory exceptions, IServerThreadLoop processing, WorkerMeasurements measurements)
        : this(inbox, loop, scheduler, exceptions, processing)
    {
        Measurements = measurements ?? throw new ArgumentNullException(nameof(measurements));
        _inboxIn = new ObservedWorkerProducer(inbox, measurements);
    }

    public int ThreadId => Volatile.Read(ref _threadId);
    public int InboxDepth => _inboxOut.Count;
    public WorkerMeasurements? Measurements { get; }

    public Task Start()
    {
        if (Interlocked.Exchange(ref _started, 1) == 1)
        {
            throw _exceptions.InvalidOperation("The server thread has already been started.");
        }
        return Task.Factory.StartNew(Run, TaskCreationOptions.LongRunning);
    }

    public void Run()
    {
        Volatile.Write(ref _threadId, Environment.CurrentManagedThreadId);
        _loop.Add(this);
        foreach (var tick in _loop.Consume())
        {
            tick.Execute();
        }
    }

    public void Execute()
    {
        _processing.Step();
        if (_processing.IsRunning)
        {
            _loop.Add(this);
        }
        else
        {
            _loop.CompleteAdding();
        }
    }

    public void Add(ICommand command) => _inboxIn.Add(command);

    public bool TryAdd(ICommand command) => _inboxIn.TryAdd(command);

    public void Interrupt(ICommand command) => _inboxIn.AddFirst(command);

    public void Schedule(ICommand command) => _scheduler.Add(command);

    public void UpdateBehaviour(Action behaviour) => _processing.UpdateBehaviour(behaviour);

    public void HardStop()
    {
        Interlocked.Exchange(ref _closing, 1);
        _inboxIn.CompleteAdding();
        _processing.StopImmediately();
    }

    public void SoftStop()
    {
        Interlocked.Exchange(ref _closing, 1);
        _inboxIn.CompleteAdding();
        _processing.SwitchToDrain();
    }
}
