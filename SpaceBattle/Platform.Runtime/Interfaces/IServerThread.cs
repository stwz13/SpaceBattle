namespace Platform.Runtime;

public interface IServerThread
{
    int ThreadId { get; }
    bool IsStopping { get; }
    Task Start();
    void Add(ICommand command);
    bool TryAdd(ICommand command);
    void Interrupt(ICommand command);
    void Schedule(ICommand command);
    void UpdateBehaviour(Action behaviour);
    void HardStop();
    void SoftStop();
}
