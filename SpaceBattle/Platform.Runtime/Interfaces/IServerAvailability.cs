namespace Platform.Runtime;

public interface IServerAvailability
{
    bool IsRunning { get; }
    void EnsureRunning();
}
