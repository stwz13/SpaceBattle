using App;

namespace SpaceBattle.Lib;

public static class GamePlacement
{
    public static Func<IPlacementLease> Create(Func<string, ICommandTarget> find)
    {
        var registry = Ioc.Resolve<IManagedGameRegistry>(RuntimeServiceDependencies.Registry);
        var gate = Ioc.Resolve<SemaphoreSlim>(RuntimeServiceDependencies.Lifecycle);
        var route = Ioc.Resolve<RebalanceRouting>(RuntimeServiceDependencies.RebalanceRoute);
        return Create(gate, registry,
            Ioc.Resolve<Func<string, IManagedGame>>(RuntimeServiceDependencies.Restore),
            Ioc.Resolve<Func<IManagedGame, ICommandTarget?, IManagedGameHost>>(RuntimeServiceDependencies.HostFactory),
            route.WithFallback(find), () => [],
            Ioc.Resolve<int>(TransferDependencies.BufferCapacity));
    }

    public static Func<IPlacementLease> Create(SemaphoreSlim gate, IManagedGameRegistry registry,
        Func<string, IManagedGame> restore, Func<IManagedGame, ICommandTarget?, IManagedGameHost> hostFactory,
        Func<string, ICommandTarget> route, Func<List<IMessage>> buffer, int limit)
    {
        var relocation = new GameRelocation(restore, hostFactory, route, buffer, limit);
        return () => new GamePlacementLease(gate, registry, relocation);
    }
}
