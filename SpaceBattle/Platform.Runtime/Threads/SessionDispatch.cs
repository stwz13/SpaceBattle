namespace Platform.Runtime;

/// <summary>Coalesces wakeups. Only one step may be queued or executing per session thread.</summary>
internal sealed class SessionDispatch(IServerThreadLoop loop, Action<ICommand> enqueue,
    Func<bool> ready, Action failed) : ICommand
{
    private readonly TaskCompletionSource _completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly object _gate = new();
    private bool _pending;
    private int _started;

    public Task Start()
    {
        if (Interlocked.Exchange(ref _started, 1) != 0)
            throw new InvalidOperationException("Session thread already started.");
        Wake();
        return _completion.Task;
    }

    public void Wake()
    {
        lock (_gate)
        {
            if (!_pending && Volatile.Read(ref _started) != 0) Dispatch();
        }
    }

    private void Dispatch()
    {
        if (!loop.IsRunning)
        {
            _completion.TrySetResult();
            return;
        }
        _pending = ready();
        if (_pending) enqueue(this);
    }

    void ICommand.Execute()
    {
        try
        {
            loop.Step();
            lock (_gate) Dispatch();
        }
        catch (Exception error)
        {
            failed();
            _completion.TrySetException(error);
        }
    }
}
