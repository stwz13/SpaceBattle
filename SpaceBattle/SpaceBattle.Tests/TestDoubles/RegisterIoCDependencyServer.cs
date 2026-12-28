using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

public class RegisterIoCDependencyServer : ICommand
{
    private readonly int _threadCount;
    internal IServerThreadTopologyFactory? TopologyFactory { get; init; }
    internal IServerThreadRemovalExecutor? ThreadRemoval { get; init; }

    public RegisterIoCDependencyServer(int threadCount)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(threadCount, 1);
        _threadCount = threadCount;
    }

    public void Execute()
    {
        var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Current"));
        var ring = Ioc.Resolve<IConsistentHashRing<IServerThread>>(RoutingDependencies.Ring);
        IServerThread CreateThread() =>
            ScopeExecution.InScope(scope, () => Ioc.Resolve<IServerThread>(ServerThreadDependencies.Create));
        ICommand SoftStop(IServerThread thread) =>
            ScopeExecution.InScope(scope, () => Ioc.Resolve<global::Platform.Runtime.ICommand>(ServerThreadDependencies.SoftStop, thread));
        ICommand HardStop(IServerThread thread) =>
            ScopeExecution.InScope(scope, () => Ioc.Resolve<global::Platform.Runtime.ICommand>(ServerThreadDependencies.HardStop, thread));
        var topology = TopologyFactory is { } factory ? factory.Create(ring, CreateThread) : new ServerThreadTopology(ring, CreateThread);
        var server = new Server(topology, SoftStop, HardStop, ThreadRemoval ?? new ServerThreadRemovalService(SoftStop), _threadCount);
        ExecutionServices.Bind(server);
    }
}
