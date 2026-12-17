namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyServerFoundation(ServerOptions options) : ICommand
{
    internal ServerExtensionRegistration? Extensions { get; init; }

    public void Execute()
    {
        new RegisterIoCDependencyExceptionFactory().Execute();
        new RegisterIoCDependencyGameWorldFactory(Extensions?.Worlds ?? new GameWorldFactory()).Execute();
        new RegisterIoCDependencyGameItemFactory { Factory = Extensions?.GameItems }.Execute();
        new RegisterIoCDependencyGameQuantum(TimeSpan.FromMilliseconds(options.Scheduling.QuantumMilliseconds)).Execute();
        new RegisterIoCDependencyGame { CreateQueue = Extensions?.GameQueues ?? (() => new GameQueue()) }.Execute();
        var handler = new DeferredExceptionHandler();
        IoCRegistrar.Register(ServerThreadDependencies.ExceptionHandler, _ => handler);
        if (options.Queues.PriorityQueues)
            new RegisterIoCDependencyPriorityThreads(options.Queues.InboxCapacity)
            {
                Inbox = Extensions?.ThreadInboxes,
                Scheduler = Extensions?.ThreadSchedulers,
                LoopFactory = Extensions?.ThreadLoops
            }.Execute();
        else
            new RegisterIoCDependencyServerThread(options.Queues.InboxCapacity)
            {
                Inbox = Extensions?.ThreadInboxes,
                Scheduler = Extensions?.ThreadSchedulers,
                LoopFactory = Extensions?.ThreadLoops
            }.Execute();
        new RegisterIoCDependencyRouting(options.Placement.RingReplicas).Execute();
        new RegisterIoCDependencyGameRunner { Factory = Extensions?.GameRunners ?? new GameRunnerFactory() }.Execute();
        new RegisterIoCDependencyMessages().Execute();
        new RegisterIoCDependencyServer(options.Threads.ThreadCount)
        {
            TopologyFactory = Extensions?.ThreadTopology,
            ThreadRemoval = Extensions?.ThreadRemoval
        }.Execute();
    }
}
