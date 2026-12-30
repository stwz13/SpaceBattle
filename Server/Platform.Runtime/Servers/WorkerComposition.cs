namespace Platform.Runtime;

internal static class WorkerComposition
{
    public static WorkerRuntime Create(WorkerSettings settings, Func<IServerThread> createWorker,
        IConsistentHashRing<IServerThread> routes, IWorkerPlacement placement,
        IServerThreadTopologyFactory? topologyFactory, IServerThreadRemovalExecutor? removal)
    {
        ArgumentNullException.ThrowIfNull(routes);
        ArgumentNullException.ThrowIfNull(placement);
        var topology = topologyFactory is null
            ? new ServerThreadTopology(routes, createWorker)
            : topologyFactory.Create(routes, createWorker);
        var errors = new ExceptionFactory();
        ICommand Stop(IServerThread worker) => new SoftStopCommand(worker, errors);
        var server = new Server(topology, Stop, worker => new HardStopCommand(worker, errors),
            removal ?? new ServerThreadRemovalService(Stop), settings.Threads);
        var pool = new ServerWorkPool(routes, server);

        IApplicationBinding Bind(IExceptionHandler handler)
        {
            var lifetime = new WorkLifetime();
            var targets = new ApplicationTargets(server, routes.Find, lifetime, new SafeThreadCommandReceiver(handler));
            return new ExecutionBinding(lifetime, targets, targets.Find, targets.StopTarget,
                acquire => placement.Register(lifetime, acquire));
        }

        return new WorkerRuntime(settings, server, pool, placement, Bind);
    }
}
