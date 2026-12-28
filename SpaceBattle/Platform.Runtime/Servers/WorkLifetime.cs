namespace Platform.Runtime;

internal sealed class WorkLifetime : IExecutionLifetime, IWorkAdmission
{
    private readonly object _gate = new();
    private readonly TaskCompletionSource _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private int _pending;
    private Exception? _failure;
    private enum Phase { Created, Running, Draining, Canceled }
    private volatile Phase _phase;

    public bool IsRunning => _phase == Phase.Running;
    public bool Accepting => IsRunning;
    public bool Canceled => _phase == Phase.Canceled;

    public void Start()
    {
        lock (_gate)
        {
            if (_phase != Phase.Created) throw new InvalidOperationException("Application already started or closed.");
            _phase = Phase.Running;
        }
    }

    public void EnsureRunning()
    {
        if (!IsRunning) throw new InvalidOperationException("Application is not running.");
    }

    public bool Enter(bool continuation)
    {
        lock (_gate)
        {
            if (!IsRunning && !(continuation && _phase == Phase.Draining && _pending > 0)) return false;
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

    public Task SoftStop() => Stop(Phase.Draining);
    public Task HardStop() => Stop(Phase.Canceled);
    public void Fail(Exception error) => Stop(Phase.Canceled, error);

    private Task Stop(Phase phase, Exception? error = null)
    {
        lock (_gate)
        {
            if (!Canceled) _phase = phase;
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
