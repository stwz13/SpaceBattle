using App;
using App.Scopes;

namespace Platform.Runtime;

internal static class WorkerComposition
{
    public static WorkerRuntime Create(WorkerHostBuilder builder, WorkerSettings settings, ICommandReceiver receiver)
    {
        new InitCommand().Execute();
        var previous = Ioc.Resolve<object>("IoC.Scope.Current");
        try
        {
            EnterChild();
            new RegisterWorkerDefaults(builder, settings, receiver).Execute();
            EnterChild();
            builder.Configure();
            return Assemble(settings);
        }
        finally
        {
            Ioc.Resolve<App.ICommand>("IoC.Scope.Current.Set", previous).Execute();
        }
    }

    private static void EnterChild() =>
        Ioc.Resolve<App.ICommand>("IoC.Scope.Current.Set", Ioc.Resolve<object>("IoC.Scope.Create")).Execute();

    private static WorkerRuntime Assemble(WorkerSettings settings)
    {
        var routes = WorkerDependencies.Routes.Resolve();
        var placement = WorkerDependencies.Placement.Resolve();
        ArgumentNullException.ThrowIfNull(routes);
        ArgumentNullException.ThrowIfNull(placement);
        var topology = WorkerDependencies.Topology.Resolve()(routes, WorkerDependencies.Thread.Resolve());
        var stop = WorkerDependencies.SoftStop.Resolve();
        var errors = WorkerDependencies.Errors.Resolve();
        var server = new Server(topology, stop, WorkerDependencies.HardStop.Resolve(),
            WorkerDependencies.Removal.Resolve()(stop), settings.Threads);
        var pool = new ServerWorkPool(routes, server);

        IApplicationBinding Bind(IExceptionHandler handler)
        {
            var lifetime = new WorkLifetime();
            var targets = new ApplicationTargets(server, routes.Find, lifetime, errors(handler));
            return new ExecutionBinding(lifetime, targets, targets.Find, targets.StopTarget,
                acquire => placement.Register(lifetime, acquire));
        }

        return new WorkerRuntime(settings, server, pool, placement, Bind);
    }
}
