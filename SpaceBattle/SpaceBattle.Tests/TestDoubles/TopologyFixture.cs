using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

// Low-level topology tests exercise the server directly, including physical thread removal.
internal sealed class TopologyFixture(WorkerSettings options, WorkerFactories? factories = null, Action<WorkerAdministration>? ready = null) : IExecutionRegistration, IServerExtension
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
        if (options.PriorityQueues)
            new RegisterIoCDependencyPriorityThreads(options.Capacity)
            {
                Inbox = factories?.ThreadInboxes,
                Scheduler = factories?.ThreadSchedulers,
                LoopFactory = factories?.ThreadLoops
            }.Execute();
        else
            new RegisterIoCDependencyServerThread(options.Capacity)
            {
                Inbox = factories?.ThreadInboxes,
                Scheduler = factories?.ThreadSchedulers,
                LoopFactory = factories?.ThreadLoops
            }.Execute();
        new RegisterIoCDependencyRouting(options.Replicas).Execute();
        new RegisterIoCDependencyServer(options.Threads)
        {
            TopologyFactory = factories?.ThreadTopology,
            ThreadRemoval = factories?.ThreadRemoval
        }.Execute();
    }
}
