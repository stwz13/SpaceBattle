using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

// Low-level topology tests exercise the server directly, including physical thread removal.
internal sealed class TopologyFixture(ServerOptions options, WorkerFactories? factories = null, Action<WorkerAdministration>? ready = null) : IExecutionRegistration, IServerExtension
{
    public void Configure(ServerExtensionRegistration registration)
    {
        registration.AfterCommands(_ =>
        {
            new RegisterIoCDependencyRebalancing().Execute();
            new RegisterIoCDependencyThreadRemoval().Execute();
            ready?.Invoke(App.Ioc.Resolve<WorkerAdministration>("Host.Administration"));
        });
    }

    public void Bind(IExceptionHandler errors)
    {
        var queues = options.Queues;
        var placement = options.Placement;
        var threads = options.Threads;
        if (queues.PriorityQueues)
            new RegisterIoCDependencyPriorityThreads(queues.InboxCapacity)
            {
                Inbox = factories?.ThreadInboxes,
                Scheduler = factories?.ThreadSchedulers,
                LoopFactory = factories?.ThreadLoops
            }.Execute();
        else
            new RegisterIoCDependencyServerThread(queues.InboxCapacity)
            {
                Inbox = factories?.ThreadInboxes,
                Scheduler = factories?.ThreadSchedulers,
                LoopFactory = factories?.ThreadLoops
            }.Execute();
        new RegisterIoCDependencyRouting(placement.RingReplicas).Execute();
        new RegisterIoCDependencyServer(threads.ThreadCount)
        {
            TopologyFactory = factories?.ThreadTopology,
            ThreadRemoval = factories?.ThreadRemoval
        }.Execute();
    }
}
