using Platform.Contracts;

namespace Platform.Runtime;

internal sealed record WorkerRuntime(WorkerSettings Settings, IServer Server, IWorkPool Workers,
    IWorkerPlacement Placement, Func<IExceptionHandler, IApplicationBinding> Bind);
