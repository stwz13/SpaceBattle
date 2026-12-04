using App;
using App.Scopes;
using Moq;
using SpaceBattle.Lib;
using Command = SpaceBattle.Lib.ICommand;

namespace SpaceBattle.Tests;

public sealed class RuntimeDependencyContractsTests
{
    [Fact]
    public void Runtime_And_Storage_Require_Their_Delegates_And_Adapters()
    {
        ExtensionDependencyBranchTests.VerifyGuards("ManagedGame",
            [Mock.Of<IGame>(), Mock.Of<IGameScope>(), Mock.Of<IGameExecutionState>()], "inner", "scope", "state");
        ExtensionDependencyBranchTests.VerifyGuards("ThreadErrorShutdown",
            [Mock.Of<IManagedGameRegistry>(), Mock.Of<IServerThreadControl>()], "games", "server");
        ExtensionDependencyBranchTests.VerifyGuards("GameArrival",
            [new object(), (Action<IReadOnlyCollection<IMessage>>)(_ => { }), (Action)(() => { })], "gate", "commit", "abort");
        ExtensionDependencyBranchTests.VerifyGuards("TransactionalGameItemStorage",
            [new GameItemStorage(), (Func<ITransactionUndo?>)(() => null)], "storage", "undo");
    }
    [Fact]
    public void Runtime_Services_Reject_Missing_Dependencies_Before_Starting_An_Operation()
    {
        using var gate = new SemaphoreSlim(1);
        var catalog = Mock.Of<IManagedGameRegistry>();
        var server = Mock.Of<IServer>();
        Func<string, IManagedGame> create = _ => Mock.Of<IManagedGame>();
        Func<IManagedGame, IServerThread?, IManagedGameHost> hostFactory = (_, _) => Mock.Of<IManagedGameHost>();
        Func<List<IMessage>> buffer = () => [];
        Func<string, IServerThread> route = _ => Mock.Of<IServerThread>();
        Func<IRemoteServer> self = () => Mock.Of<IRemoteServer>();
        Func<Action<IReadOnlyCollection<IMessage>>, Action, IGameArrival> arrive = (_, _) => Mock.Of<IGameArrival>();

        ExtensionDependencyBranchTests.VerifyGuards(nameof(GameLifecycle), [server, catalog, gate, create, hostFactory],
            "server", "games", "lifecycle", "create", "hostFactory");
        ExtensionDependencyBranchTests.VerifyGuards(nameof(GameSnapshotService),
            [server, catalog, gate, create, Mock.Of<IGameStarter>()], "server", "registry", "lifecycle", "restore", "starter");
        ExtensionDependencyBranchTests.VerifyGuards(nameof(GameRebalanceService), [server, catalog, gate, create, hostFactory, route, buffer, 1],
            "server", "registry", "lifecycle", "restore", "hostFactory", "Route", "TransferBuffer");
        ExtensionDependencyBranchTests.VerifyGuards(nameof(GameTransferService), [server, catalog, gate, create, hostFactory, buffer, arrive, 1, self],
            "server", "registry", "lifecycle", "restore", "hostFactory", "TransferBuffer", "ArrivalFactory", "Self");
        ExtensionDependencyBranchTests.VerifyGuards(nameof(ThreadRemovalService),
            [server, Mock.Of<IGameRebalanceService>(), gate], "server", "rebalancing", "lifecycle");
        ExtensionDependencyBranchTests.VerifyGuards(nameof(GameRuntime),
            [server, catalog, Mock.Of<IGameLifecycle>(), Mock.Of<IServerSnapshots>()], "server", "registry", "games", "snapshots");
        ExtensionDependencyBranchTests.VerifyGuards(nameof(GameRuntime),
            [server, catalog, Mock.Of<IGameLifecycle>(), Mock.Of<IServerSnapshots>(),
                Mock.Of<IGameTransferService>(), Mock.Of<IGameRebalanceService>(), Mock.Of<IThreadRemoval>()],
            "transfers", "rebalancing", "threadRemoval");
    }

    [Fact]
    public void Managed_Host_And_Transfer_Reject_Missing_Dependencies()
    {
        var lifecycle = Mock.Of<IGameHostLifecycle>();
        Func<IGameRunner, IMessage, Command> post = (_, _) => new CallbackCommand(() => { });
        Func<IServerThread, Action, Task> invoke = (_, action) => Task.Run(action);
        Func<IGame, Action<string>, Command> snapshot = (_, receive) => new CallbackCommand(() => receive("snapshot"));
        Func<IGameRunner, IServerThread, Action, Task> enqueue = (_, _, action) => Task.Run(action);
        Action<IGameRunner> wake = _ => { };
        Func<Task<string>> pause = () => Task.FromResult("snapshot");
        Func<IReadOnlyCollection<IMessage>, Task> resume = _ => Task.CompletedTask;

        ExtensionDependencyBranchTests.VerifyGuards(nameof(ManagedGameHost),
            [Mock.Of<IManagedGame>(), Mock.Of<IServerThread>(), Mock.Of<IGameRunner>(), new object(), post,
                invoke, snapshot, enqueue, wake, lifecycle],
            "game", "thread", "runner", "gate", "post", "invoke", "snapshot", "enqueue", "wake", "lifecycle");
        ExtensionDependencyBranchTests.VerifyGuards(nameof(GameHostTransferService),
            [lifecycle, new object(), pause, resume], "lifecycle", "gate", "pause", "resume");
        ExtensionDependencyBranchTests.VerifyGuards(nameof(ServerApplication),
            [Mock.Of<IGameRuntime>(), Mock.Of<IPlayerTokenValidator>(),
                (Func<PlayerIdentity, IMessageReceiver>)(_ => Mock.Of<IMessageReceiver>()),
                Mock.Of<ISnapshotStore>(), new ServerOptions(), new object()],
            "runtime", "tokens", "receiver", "store", "options", "gate");
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Direct_Foundation_Registration_Uses_Stock_Components_Without_Extensions(bool priority)
    {
        new InitCommand().Execute();
        using var scope = new GameScope(Ioc.Resolve<object>("IoC.Scope.Create")).Enter();

        new RegisterIoCDependencyServerFoundation(new ServerOptions { PriorityQueues = priority }).Execute();

        var game = Ioc.Resolve<IGame>(GameDependencies.Create, "foundation");
        var thread = Ioc.Resolve<IServerThread>(ServerThreadDependencies.Create);
        Assert.Equal("foundation", game.Id);
        Assert.IsType<ServerThread>(thread);
        Assert.IsType<GameRunner>(Ioc.Resolve<IGameRunner>(GameDependencies.Runner, game, thread));
    }

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void Default_Battle_Progress_Uses_Start_And_Finish_Flags(bool started, bool finished, bool running)
    {
        var progress = new Mock<IBattleExecutionProgress> { CallBase = true };
        progress.SetupGet(value => value.Current).Returns(new BattleProgress(started, finished, null));

        Assert.Equal(running, progress.Object.IsInProgress);
    }
}
