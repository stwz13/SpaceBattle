namespace Platform.Runtime;

public interface IServerThread : ICommandTarget
{
    Task Start();
    void Interrupt(ICommand command);
    void UpdateBehaviour(Action behaviour);
    void HardStop();
    void SoftStop();
}
