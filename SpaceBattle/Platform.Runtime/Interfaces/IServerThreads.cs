namespace Platform.Runtime;

public interface IServerThreads
{
    int ThreadCount { get; }
    IServerThread AddThread();
}
