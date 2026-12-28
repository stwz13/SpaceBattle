using Platform.Contracts;

namespace Platform.Runtime;

public interface IWorkerHost
{
    IWorkPool Workers { get; }
    IApplicationBinding Attach(IExceptionHandler errors);
}
