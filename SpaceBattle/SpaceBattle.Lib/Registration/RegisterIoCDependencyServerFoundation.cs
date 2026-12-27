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
        new RegisterIoCDependencyGameRunner { Factory = Extensions?.GameRunners ?? new GameRunnerFactory() }.Execute();
        new RegisterIoCDependencyMessages().Execute();
        new RegisterIoCDependencyRouting(placement.RingReplicas).Execute();
        if (Extensions?.Workers is { } workers)
        {
            var routes = App.Ioc.Resolve<IConsistentHashRing<IServerThread>>(RoutingDependencies.Ring);
            RegisterIoCDependencyServer.Bind(workers.Attach(handler, routes));
            return;
        }
        new RegisterIoCDependencyServer(threads.ThreadCount)
        {
            TopologyFactory = Extensions?.ThreadTopology,
            ThreadRemoval = Extensions?.ThreadRemoval
        }.Execute();
    }
}
