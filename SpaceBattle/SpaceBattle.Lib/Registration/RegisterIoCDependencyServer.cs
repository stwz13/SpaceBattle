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
        Bind(server);
    }

    internal static void Bind(IExecutionLifetime server)
    {
        Register(ServerDependencies.Instance, args => Checked(args, server));
        Register(ServerDependencies.Start, args => Checked(args, new StartServerCommand(server)));
        Register(ServerDependencies.SoftStop, args => Checked(args, new SoftStopServerCommand(server)));
        Register(ServerDependencies.HardStop, args => Checked(args, new HardStopServerCommand(server)));
    }


    private static object Checked(object[] args, object result) =>
        args.Length == 0 ? result : throw new ArgumentException("Server dependencies take no arguments.");

    private static void Register(string key, Func<object[], object> strategy) =>
        Ioc.Resolve<App.ICommand>("IoC.Register", key, strategy).Execute();
}
