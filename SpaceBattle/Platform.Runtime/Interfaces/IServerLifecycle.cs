namespace Platform.Runtime;

public interface IServerLifecycle
{
    void Start();
    Task SoftStop();
    Task HardStop();
}
