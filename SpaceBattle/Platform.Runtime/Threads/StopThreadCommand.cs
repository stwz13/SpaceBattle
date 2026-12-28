namespace Platform.Runtime;

public class StopThreadCommand : ICommand
{
    private readonly IServerThread _thread;
    private readonly IThreadStopControl _control;
    private readonly IThreadStopStrategy _strategy;
    private readonly IExceptionFactory _exceptions;
    private readonly string _name;

    public StopThreadCommand(IServerThread thread, IExceptionFactory exceptions, IThreadStopStrategy strategy)
        : this(thread, exceptions, strategy, nameof(StopThreadCommand)) { }

    protected StopThreadCommand(IServerThread thread, IExceptionFactory exceptions, IThreadStopStrategy strategy, string name)
    {
        _thread = thread ?? throw new ArgumentNullException(nameof(thread));
        _exceptions = exceptions ?? throw new ArgumentNullException(nameof(exceptions));
        _strategy = strategy ?? throw new ArgumentNullException(nameof(strategy));
        _control = new ThreadStopControl(thread);
        _name = name;
    }

    public void Execute()
    {
        if (Environment.CurrentManagedThreadId != _thread.ThreadId)
            throw _exceptions.InvalidOperation($"{_name} can only be executed by the thread it stops.");

        _strategy.Apply(_control);
    }
}
