using ICommand = Platform.Runtime.ICommand;
using App;
namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyRebalancing : ICommand
{
    public void Execute()
    {
        var runtime = Ioc.Resolve<GameRuntime>(RuntimeDependencies.Games);
        var routing = Ioc.Resolve<RebalanceRouting>(RuntimeServiceDependencies.RebalanceRoute);
        var ring = Ioc.Resolve<IRouteLookup<ICommandTarget>>(RoutingDependencies.Ring);
        runtime.Rebalancing = new GameRebalanceService(Ioc.Resolve<IServerThreads>(ServerDependencies.Instance),
            Ioc.Resolve<IManagedGameRegistry>(RuntimeServiceDependencies.Registry),
            Ioc.Resolve<SemaphoreSlim>(RuntimeServiceDependencies.Lifecycle),
            Ioc.Resolve<Func<string, IManagedGame>>(RuntimeServiceDependencies.Restore),
            Ioc.Resolve<Func<IManagedGame, ICommandTarget?, IManagedGameHost>>(RuntimeServiceDependencies.HostFactory),
            routing.WithFallback(ring.Find),
            () => new List<IMessage>(), Ioc.Resolve<int>(TransferDependencies.BufferCapacity));
        IoCRegistrar.Register(RebalanceDependencies.AddThread, args => args.Length == 0
            ? runtime.AddThread() : throw new ArgumentException("Adding a thread takes no arguments."));
        IoCRegistrar.Register(RebalanceDependencies.Rebalance, args => args.Length == 0
            ? runtime.Rebalance() : throw new ArgumentException("Rebalancing takes no arguments."));
    }
}
