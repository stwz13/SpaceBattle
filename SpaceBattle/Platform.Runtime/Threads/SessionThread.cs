namespace Platform.Runtime;

/// <summary>One application lane. Only the owning worker runs its loop, one step per turn.</summary>
internal sealed class SessionThread : IServerThread
{
    private readonly IServerThread _worker;
    private readonly ICommandQueue _inbox;
    private readonly IScheduler _scheduler = new QueueScheduler();
    private readonly IServerThreadLoop _loop;
    private readonly SessionDispatch _dispatch;
    private volatile bool _closing;

    public SessionThread(IServerThread worker, int capacity, IExceptionHandler errors)
    {
        _worker = worker;
        _inbox = new BlockingCommandQueue(capacity);
        _loop = new ServerThreadLoop(_inbox, _scheduler, new SafeThreadCommandReceiver(errors));
        _dispatch = new SessionDispatch(_loop, worker.Add, HasWork, CompleteInbox);
    }

    public int ThreadId => _worker.ThreadId;
    public bool IsStopping => _closing;

    public Task Start() => _dispatch.Start();

    public void Add(ICommand command) { _inbox.Add(command); _dispatch.Wake(); }
    public void Interrupt(ICommand command) { _inbox.AddFirst(command); _dispatch.Wake(); }
    public bool TryAdd(ICommand command)
    {
        var accepted = _inbox.TryAdd(command);
        _dispatch.Wake();
        return accepted;
    }

    public void Schedule(ICommand command) { _scheduler.Add(command); _dispatch.Wake(); }
    public void UpdateBehaviour(Action behaviour) => _loop.UpdateBehaviour(behaviour);
    public void SoftStop() => Close(_loop.SwitchToDrain);
    public void HardStop() => Close(_loop.StopImmediately);

    private void Close(Action stop)
    {
        stop();
        CompleteInbox();
        _dispatch.Wake();
    }

    private bool HasWork() => _closing || _inbox.Count > 0 || _scheduler.HasCommand();

    private void CompleteInbox()
    {
        _inbox.CompleteAdding();
        _closing = true;
    }
}
