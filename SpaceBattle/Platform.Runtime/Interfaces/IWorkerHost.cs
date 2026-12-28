using Platform.Contracts;

namespace Platform.Runtime;

public interface IWorkerHost
{
    WorkerSettings Settings { get; }
    IWorkPool Workers { get; }
    IApplicationBinding Attach(IExceptionHandler errors);
}
