namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyServerFoundation(ServerOptions options) : ICommand
{
    internal ServerExtensionRegistration? Extensions { get; init; }

    public void Execute()
    {
        new RegisterIoCDependencyExceptionFactory().Execute();
        new RegisterIoCDependencyGameWorldFactory(Extensions?.Worlds ?? new GameWorldFactory()).Execute();
        new RegisterIoCDependencyGameItemFactory { Factory = Extensions?.GameItems }.Execute();
        new RegisterIoCDependencyGameQuantum(TimeSpan.FromMilliseconds(options.QuantumMilliseconds)).Execute();
        new RegisterIoCDependencyGame { CreateQueue = Extensions?.GameQueues ?? (() => new GameQueue()) }.Execute();
        var handler = new DeferredExceptionHandler();
        IoCRegistrar.Register(ServerThreadDependencies.ExceptionHandler, _ => handler);
        if (options.PriorityQueues)
            new RegisterIoCDependencyPriorityThreads(options.InboxCapacity)
            {
                Inbox = Extensions?.ThreadInboxes,
                Scheduler = Extensions?.ThreadSchedulers,
                LoopFactory = Extensions?.ThreadLoops
            }.Execute();
        else
            new RegisterIoCDependencyServerThread(options.InboxCapacity)
            {
                Inbox = Extensions?.ThreadInboxes,
                Scheduler = Extensions?.ThreadSchedulers,
                LoopFactory = Extensions?.ThreadLoops
            }.Execute();
        new RegisterIoCDependencyRouting(options.RingReplicas).Execute();
        new RegisterIoCDependencyGameRunner { Factory = Extensions?.GameRunners ?? new GameRunnerFactory() }.Execute();
        new RegisterIoCDependencyMessages().Execute();
        new RegisterIoCDependencyServer(options.ThreadCount)
        {
            TopologyFactory = Extensions?.ThreadTopology,
            ThreadRemoval = Extensions?.ThreadRemoval
        }.Execute();
    }
}
