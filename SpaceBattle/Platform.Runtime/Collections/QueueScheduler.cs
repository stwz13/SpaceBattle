namespace Platform.Runtime;

public class QueueScheduler : IScheduler
{
    private readonly Queue<ICommand> _commands = new();

    public bool HasCommand()
    {
        lock (_commands) return _commands.Count > 0;
    }

    public ICommand Select()
    {
        lock (_commands) return _commands.Dequeue();
    }

    public void Add(ICommand cmd)
    {
        ArgumentNullException.ThrowIfNull(cmd);
        lock (_commands) _commands.Enqueue(cmd);
    }
}
