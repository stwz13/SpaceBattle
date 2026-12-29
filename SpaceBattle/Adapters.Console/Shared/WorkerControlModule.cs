using Platform.Contracts;
using Platform.Runtime;

public sealed class WorkerControlModule(IWorkerCapacity capacity) : IApplicationModule
{
    public string Id => "host.workers";
    public int SdkVersion => 1;

    public void Configure(IModuleRegistration registration)
    {
        registration.ProvideFactory<ISharedCommand, RemoveWorker>(() => new RemoveWorker(capacity),
            Lifetime.Process, multiple: true);
        registration.ProvideFactory<ISharedCommand, AddWorker>(() => new AddWorker(capacity),
            Lifetime.Process, multiple: true);
        registration.ProvideFactory<ISharedCommand, RebalanceWorkers>(() => new RebalanceWorkers(capacity),
            Lifetime.Process, multiple: true);
    }
}
