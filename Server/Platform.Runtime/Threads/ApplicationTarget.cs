namespace Platform.Runtime;

/// <summary>Decorates submissions to an existing worker. Owns no queue or scheduler.</summary>
internal sealed class ApplicationTarget(ICommandTarget worker, IWorkAdmission lifetime, ICommandReceiver receiver)
    : ICommandTarget
{
    private volatile bool _disabled;
    public int ThreadId => worker.ThreadId;
    public bool IsStopping => !lifetime.Accepting || _disabled;
    internal void Disable() => _disabled = true;

    public bool TryAdd(ICommand command) => Submit(command, worker.TryAdd);

    public void Add(ICommand command)
    {
        if (!Submit(command, item => { worker.Add(item); return true; }))
            throw new InvalidOperationException("Application closed.");
    }

    public void Schedule(ICommand command)
    {
        if (ThreadId == Environment.CurrentManagedThreadId)
            Submit(command, item => { worker.Schedule(item); return true; }, true);
        else
            Add(command);
    }

    private bool Submit(ICommand command, Func<ICommand, bool> post, bool continuation = false)
    {
        ArgumentNullException.ThrowIfNull(command);
        if (_disabled || !lifetime.Enter(continuation)) return false;
        var accepted = false;
        try { return accepted = post(new ApplicationCommand(lifetime, receiver, command, () => _disabled)); }
        finally { if (!accepted) lifetime.Leave(); }
    }
}
