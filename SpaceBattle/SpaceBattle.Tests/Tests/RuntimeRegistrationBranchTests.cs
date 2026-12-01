using App;
using Moq;
using SpaceBattle.Lib;
using GameCommand = SpaceBattle.Lib.ICommand;

namespace SpaceBattle.Tests;

public sealed class RuntimeRegistrationBranchTests
{
    [Fact]
    public void Error_Recovery_Stops_Only_Games_Assigned_To_The_Current_Thread()
    {
        var currentId = Environment.CurrentManagedThreadId;
        var current = Mock.Of<IServerThread>(thread => thread.ThreadId == currentId);
        var other = Mock.Of<IServerThread>(thread => thread.ThreadId == currentId + 1);
        var catalog = new Mock<IServerThreadCatalog>();
        catalog.SetupGet(value => value.Threads).Returns(new (string, IServerThread, Task?)[] { ("other", other, null), ("current", current, null) });
        var affected = new Mock<IManagedGameHost>();
        affected.SetupGet(game => game.Thread).Returns(current);
        var unaffected = new Mock<IManagedGameHost>();
        unaffected.SetupGet(game => game.Thread).Returns(other);
        var registry = new Mock<IManagedGameRegistry>();
        registry.SetupGet(value => value.Games).Returns([affected.Object, unaffected.Object]);
        var control = new Mock<IServerThreadControl>(MockBehavior.Strict);
        control.Setup(value => value.StopThread(current));

        Assert.False(new StopCurrentThreadErrorAction(registry.Object, catalog.Object, control.Object).Apply("failed-game"));
        affected.Verify(game => game.StopForError(), Times.Once);
        unaffected.Verify(game => game.StopForError(), Times.Never);
        control.Verify(value => value.StopThread(current), Times.Once);
    }

    [Fact]
    public async Task Runtime_Management_And_Routing_Reject_Arguments_Outside_Their_Contracts()
    {
        await using var fixture = new RuntimeFixture();
        using (fixture.Scope.Enter())
        {
            new RegisterIoCDependencyGameTransfer().Execute();
            new RegisterIoCDependencyRebalancing().Execute();
            new RegisterIoCDependencyThreadRemoval().Execute();
            new RegisterIoCDependencyBoundedLoadRouting(0).Execute();

            Assert.Throws<ArgumentException>(() => Ioc.Resolve<object>(RebalanceDependencies.Rebalance, "extra"));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<object>(RuntimeDependencies.RemoveThread));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<object>(RuntimeDependencies.RemoveThread, 1));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<object>(RuntimeDependencies.RemoveThread, [null!]));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<IServerThread>(RoutingDependencies.Thread));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<IServerThread>(RoutingDependencies.Thread, 1));
            Assert.Throws<ArgumentException>(() => Ioc.Resolve<IServerThread>(RoutingDependencies.Thread, [null!]));
        }
    }

    [Fact]
    public async Task The_Projectile_Factory_Uses_The_Unowned_Strategy_Without_A_Shooter()
    {
        await using var fixture = new RuntimeFixture();
        using (fixture.Scope.Enter())
        {
            RuntimeFixture.Register(ComputedVelocityDependencies.Velocity, _ => new Vector(0, 0));
            new RegisterIoCDependencyProjectileFactory().Execute();
            var standard = Ioc.Resolve<IProjectileFactory>(ShootingDependencies.Factory);
            Assert.Equal(string.Empty, standard.Create(new Vector(0, 0), new Angle(0), 1, 1).GetProperty("Owner"));
            Assert.IsType<ProjectileFactory>(Ioc.Resolve<IProjectileFactory>(ShootingDependencies.Factory, "not a shooter"));
            Assert.IsType<ProjectileFactory>(Ioc.Resolve<IProjectileFactory>(ShootingDependencies.Factory, [null!]));
            var shooter = new TestGameItem();
            shooter.SetProperty("Owner", "player");
            var owned = Ioc.Resolve<IProjectileFactory>(ShootingDependencies.Factory, shooter);
            Assert.Equal("player", owned.Create(new Vector(0, 0), new Angle(0), 1, 1).GetProperty("Owner"));
        }
    }

    [Fact]
    public async Task A_Plugin_Dependency_Accepts_Only_An_Authenticated_Message_Argument()
    {
        await using var fixture = new RuntimeFixture();
        using (fixture.Scope.Enter())
        {
            const string action = "TestPlugin";
            new RegisterIoCDependencyCommandPlugins(new Dictionary<string, ICommandPlugin> { [action] = Mock.Of<ICommandPlugin>() },
                new Dictionary<string, string> { [action] = "id" }).Execute();
            var key = MessageDependencies.CommandKey(action);
            Assert.Throws<UnauthorizedAccessException>(() => Ioc.Resolve<GameCommand>(key));
            Assert.Throws<UnauthorizedAccessException>(() => Ioc.Resolve<GameCommand>(key, RuntimeFixture.Message("game", 1)));
            Assert.Throws<UnauthorizedAccessException>(() => Ioc.Resolve<GameCommand>(key, [null!]));
        }
    }

    [Fact]
    public async Task Cancelling_A_Local_Move_With_No_Transfer_Buffer_Resumes_With_No_Messages()
    {
        var gate = new object();
        var state = new GameHostLifecycle(gate);
        IReadOnlyCollection<IMessage>? replayed = null;
        var transfer = new GameHostTransferService(state, gate, () => Task.FromResult("snapshot"), messages =>
        {
            replayed = messages;
            return Task.CompletedTask;
        });
        Assert.Empty(transfer.Buffered);
        state.BeginMove();
        Assert.False(transfer.TrySend(RuntimeFixture.Message("game", 1)));
        await transfer.Cancel();
        Assert.Empty(Assert.IsAssignableFrom<IReadOnlyCollection<IMessage>>(replayed));
        Assert.Equal(GameHostState.Running, state.State);
    }
}
