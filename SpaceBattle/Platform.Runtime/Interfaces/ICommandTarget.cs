namespace Platform.Runtime;

public interface ICommandTarget
{
    int ThreadId { get; }
    bool IsStopping { get; }
    void Add(ICommand command);
    bool TryAdd(ICommand command);
    void Schedule(ICommand command);
}
