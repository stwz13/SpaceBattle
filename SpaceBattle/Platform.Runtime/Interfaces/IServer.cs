namespace Platform.Runtime;

public interface IServer : IExecutionRuntime, IServerThreads, IServerThreadRemoval, IServerThreadCatalog, IServerThreadControl
{
    IReadOnlyList<(string Id, ICommandTarget Thread, Task? Completion)> ITargetCatalog.Targets =>
        Threads.Select(entry => (entry.Id, (ICommandTarget)entry.Thread, entry.Completion)).ToArray();

    void ITargetControl.StopTarget(ICommandTarget target) =>
        StopThread(Threads.Single(entry => ReferenceEquals(entry.Thread, target)).Thread);
}
