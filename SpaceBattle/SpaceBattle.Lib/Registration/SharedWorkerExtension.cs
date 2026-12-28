using App;

namespace SpaceBattle.Lib;

public sealed class SharedWorkerExtension(IWorkerHost host) : IExecutionRegistration, IServerExtension
{
    private readonly IWorkerHost _host = host ?? throw new ArgumentNullException(nameof(host));
    public IManagedGameRegistry Registry { get; private set; } = null!;
    public SemaphoreSlim Lifecycle { get; private set; } = null!;

    public void Bind(IExceptionHandler errors)
    {
        var execution = _host.Attach(errors);
        ExecutionServices.Bind(execution);
        IoCRegistrar.Register(RoutingDependencies.Ring, _ => execution);
        IoCRegistrar.Register(RoutingDependencies.Thread, args => execution.Find((string)args[0]));
    }

    public void Configure(ServerExtensionRegistration registration)
    {
        registration.AfterCommands(_ =>
        {
            Registry = Ioc.Resolve<IManagedGameRegistry>(RuntimeServiceDependencies.Registry);
            Lifecycle = Ioc.Resolve<SemaphoreSlim>(RuntimeServiceDependencies.Lifecycle);
            var execution = Ioc.Resolve<IApplicationBinding>(ServerDependencies.Instance);
            var route = Ioc.Resolve<RebalanceRouting>(RuntimeServiceDependencies.RebalanceRoute);
            var relocation = new GameRelocation(
                Ioc.Resolve<Func<string, IManagedGame>>(RuntimeServiceDependencies.Restore),
                Ioc.Resolve<Func<IManagedGame, ICommandTarget?, IManagedGameHost>>(RuntimeServiceDependencies.HostFactory),
                route.WithFallback(execution.Find), () => [],
                Ioc.Resolve<int>(TransferDependencies.BufferCapacity));
            execution.RegisterPlacement(() => new GamePlacementLease(Lifecycle, Registry, relocation));
        });
    }
}
