namespace Platform.Runtime;

public static class WorkerDependencies
{
    public static readonly WorkerDependency<Func<int, ICommandQueue>> Inbox = new(nameof(Inbox));
    public static readonly WorkerDependency<Func<IScheduler>> Scheduler = new(nameof(Scheduler));
    public static readonly WorkerDependency<Func<IServerThread>> Thread = new(nameof(Thread));
    public static readonly WorkerDependency<IHashFunction> Hash = new(nameof(Hash));
    public static readonly WorkerDependency<IConsistentHashRing<IServerThread>> Routes = new(nameof(Routes));
    public static readonly WorkerDependency<IWorkerPlacement> Placement = new(nameof(Placement));
    public static readonly WorkerDependency<Func<IExceptionHandler, ICommandReceiver>> Errors = new(nameof(Errors));
    public static readonly WorkerDependency<Func<IServerThread, ICommand>> SoftStop = new(nameof(SoftStop));
    public static readonly WorkerDependency<Func<IServerThread, ICommand>> HardStop = new(nameof(HardStop));
    public static readonly WorkerDependency<Func<ICommandConsumer, IScheduler, ICommandReceiver, IServerThreadLoop>> Loop = new(nameof(Loop));
    public static readonly WorkerDependency<Func<IConsistentHashRing<IServerThread>, Func<IServerThread>, IServerThreadTopology>> Topology = new(nameof(Topology));
    public static readonly WorkerDependency<Func<Func<IServerThread, ICommand>, IServerThreadRemovalExecutor>> Removal = new(nameof(Removal));
}
