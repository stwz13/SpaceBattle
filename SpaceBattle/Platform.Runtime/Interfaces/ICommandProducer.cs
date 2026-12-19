namespace Platform.Runtime;

public interface ICommandProducer
{
    void Add(ICommand command);
    bool TryAdd(ICommand command);
    void AddFirst(ICommand command);
    void CompleteAdding();
}
