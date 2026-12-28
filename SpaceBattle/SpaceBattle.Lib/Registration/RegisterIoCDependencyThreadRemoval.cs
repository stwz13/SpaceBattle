using ICommand = Platform.Runtime.ICommand;
using App;
namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyThreadRemoval : ICommand
{
    public void Execute()
    {
        var runtime = Ioc.Resolve<GameRuntime>(RuntimeDependencies.Games);
        var rebalancing = runtime.Rebalancing ?? throw new InvalidOperationException("Register rebalancing before thread removal.");
        runtime.ThreadRemoval = new ThreadRemovalService(Ioc.Resolve<IServerThreadRemoval>(ServerDependencies.Instance), rebalancing,
            Ioc.Resolve<SemaphoreSlim>(RuntimeServiceDependencies.Lifecycle));
        IoCRegistrar.Register(RuntimeDependencies.RemoveThread, args => args is [string id]
            ? runtime.RemoveThread(id) : throw new ArgumentException("Expected a thread id."));
    }
}
