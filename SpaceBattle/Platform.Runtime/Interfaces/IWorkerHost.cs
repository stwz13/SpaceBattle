using Platform.Contracts;

namespace Platform.Runtime;

public interface IWorkerHost
{
    IWorkPool Workers { get; }
    IConsistentHashRing<IServerThread> Routes { get; }
    IServer Attach(IExceptionHandler errors);
}
