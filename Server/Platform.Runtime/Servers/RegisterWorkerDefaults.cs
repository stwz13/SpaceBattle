namespace Platform.Runtime;

internal sealed class RegisterWorkerDefaults(WorkerHostBuilder builder, WorkerSettings settings,
    ICommandReceiver receiver) : ICommand
{
    public void Execute()
    {
        var factories = builder.Factories;
        WorkerDependencies.Inbox.Register(() => factories.ThreadInboxes ?? Inbox);
        WorkerDependencies.Scheduler.Register(() => factories.ThreadSchedulers ?? (() => new QueueScheduler()));
        WorkerDependencies.Loop.Register(() => factories.ThreadLoops is { } loops
            ? loops.Create : (queue, scheduler, executor) => new ServerThreadLoop(queue, scheduler, executor));
        WorkerDependencies.Thread.Register(() => new WorkerThreadFactory(settings.Capacity,
            WorkerDependencies.Inbox.Resolve(), WorkerDependencies.Scheduler.Resolve(),
            WorkerDependencies.Loop.Resolve(), receiver).Create);
        WorkerDependencies.Hash.Register(() => new FnvHashFunction());
        WorkerDependencies.Routes.Register(builder.CreateRoutes);
        WorkerDependencies.Placement.Register(builder.PlacementFactory);
        WorkerDependencies.Topology.Register(() => factories.ThreadTopology is { } topology
            ? topology.Create : (routes, create) => new ServerThreadTopology(routes, create));
        WorkerDependencies.Removal.Register(() => factories.ThreadRemoval is { } removal
            ? _ => removal : stop => new ServerThreadRemovalService(stop));
        WorkerDependencies.Errors.Register(() => handler => new SafeThreadCommandReceiver(handler));
        var exceptions = new ExceptionFactory();
        WorkerDependencies.SoftStop.Register(() => thread => new SoftStopCommand(thread, exceptions));
        WorkerDependencies.HardStop.Register(() => thread => new HardStopCommand(thread, exceptions));
    }

    private ICommandQueue Inbox(int capacity) => settings.PriorityQueues
        ? new PriorityCommandQueue(capacity, new object(), new SemaphoreSlim(0), new())
        : new BlockingCommandQueue(capacity);
}
