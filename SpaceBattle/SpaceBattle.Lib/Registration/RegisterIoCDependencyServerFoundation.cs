namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyServerFoundation(ThreadOptions threads, QueueOptions queues, PlacementOptions placement, SchedulerOptions scheduling) : ICommand
{
    internal ServerExtensionRegistration? Extensions { get; init; }

    public void Execute()
    {
        new RegisterIoCDependencyExceptionFactory().Execute();
        new RegisterIoCDependencyGameWorldFactory(Extensions?.Worlds ?? new GameWorldFactory()).Execute();
        new RegisterIoCDependencyGameItemFactory { Factory = Extensions?.GameItems }.Execute();
        new RegisterIoCDependencyGameQuantum(TimeSpan.FromMilliseconds(scheduling.QuantumMilliseconds)).Execute();
        new RegisterIoCDependencyGame { CreateQueue = Extensions?.GameQueues ?? (() => new GameQueue()) }.Execute();
        var handler = new DeferredExceptionHandler();
        IoCRegistrar.Register(ServerThreadDependencies.ExceptionHandler, _ => handler);
        new RegisterIoCDependencyGameRunner { Factory = Extensions?.GameRunners ?? new GameRunnerFactory() }.Execute();
        new RegisterIoCDependencyMessages().Execute();
        if (Extensions?.Workers is { } workers)
        {
            var execution = workers.Attach(handler);
            RegisterIoCDependencyServer.Bind(execution);
            IoCRegistrar.Register(RoutingDependencies.Ring, _ => execution);
            IoCRegistrar.Register(RoutingDependencies.Thread, args => execution.Find((string)args[0]));
            return;
        }
        if (queues.PriorityQueues)
            new RegisterIoCDependencyPriorityThreads(queues.InboxCapacity)
            {
                Inbox = Extensions?.ThreadInboxes,
                Scheduler = Extensions?.ThreadSchedulers,
                LoopFactory = Extensions?.ThreadLoops
            }.Execute();
        else
            new RegisterIoCDependencyServerThread(queues.InboxCapacity)
            {
                Inbox = Extensions?.ThreadInboxes,
                Scheduler = Extensions?.ThreadSchedulers,
                LoopFactory = Extensions?.ThreadLoops
            }.Execute();
        new RegisterIoCDependencyRouting(placement.RingReplicas).Execute();
        new RegisterIoCDependencyServer(threads.ThreadCount)
        {
            TopologyFactory = Extensions?.ThreadTopology,
            ThreadRemoval = Extensions?.ThreadRemoval
        }.Execute();
    }
}
