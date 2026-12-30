namespace Platform.Runtime;

internal sealed class WorkLifetime : IExecutionLifetime, IWorkAdmission, IPlacementSession
{
    private readonly object _gate = new();
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _pending;
    private Exception? _failure;
    private volatile IWorkState _state = new PendingWork();

    public Task Completion => _closed.Task;
    public bool IsRunning => _state.Running;
    public bool Accepting => IsRunning;
    public bool Canceled => _state.Canceled;

    public void Start()
    {
        lock (_gate) _state = _state.Start();
    }

    public void EnsureRunning()
    {
        if (!IsRunning) throw new InvalidOperationException("Application is not running.");
    }

    public bool Enter(bool continuation)
    {
        lock (_gate)
        {
            if (!_state.Allows(continuation, _pending)) return false;
            _pending++;
            return true;
        }
    }

    public void Leave()
    {
        lock (_gate)
        {
            _pending--;
            CompleteIfIdle();
        }
    }

    public Task SoftStop() => Stop(state => state.Drain());
    public Task HardStop() => Stop(_ => new CanceledWork());
    public void Fail(Exception error) => Stop(_ => new CanceledWork(), error);

    private Task Stop(Func<IWorkState, IWorkState> transition, Exception? error = null)
    {
        lock (_gate)
        {
            _state = transition(_state);
            _failure ??= error;
            CompleteIfIdle();
            return _closed.Task;
        }
    }

    private void CompleteIfIdle()
    {
        if (_pending != 0 || IsRunning) return;
        if (_failure is null) _closed.TrySetResult();
        else _closed.TrySetException(_failure);
    }
}
