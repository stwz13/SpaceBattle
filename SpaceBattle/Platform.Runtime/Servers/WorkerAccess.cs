using Platform.Contracts;

namespace Platform.Runtime;

/// <summary>Application-side view. The owner retains disposal and capacity control.</summary>
public sealed class WorkerAccess(IWorkerHost host) : IWorkerHost
{
    public WorkerSettings Settings => host.Settings;
    public IWorkPool Workers => host.Workers;
    public IApplicationBinding Attach(IExceptionHandler errors) => host.Attach(errors);
}
