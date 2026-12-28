using ICommand = Platform.Runtime.ICommand;
using App;
namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyRebalancing : ICommand
{
    public void Execute()
    {
        var ring = Ioc.Resolve<IRouteLookup<ICommandTarget>>(RoutingDependencies.Ring);
        var runtime = new WorkerAdministration(Ioc.Resolve<IServer>(ServerDependencies.Instance), GamePlacement.Create(ring.Find));
        IoCRegistrar.Register("Host.Administration", _ => runtime);
        IoCRegistrar.Register(RebalanceDependencies.AddThread, args => args.Length == 0
            ? runtime.AddThread() : throw new ArgumentException("Adding a thread takes no arguments."));
        IoCRegistrar.Register(RebalanceDependencies.Rebalance, args => args.Length == 0
            ? runtime.Rebalance() : throw new ArgumentException("Rebalancing takes no arguments."));
    }
}
