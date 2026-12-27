using Platform.Contracts;

namespace Platform.Runtime;

public interface IWorkerHost
{
    IWorkPool Workers { get; }
    IServer Attach(IExceptionHandler errors, IConsistentHashRing<IServerThread> routes);
}
