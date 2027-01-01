using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public partial class RuntimeAbstractionTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Legacy_Catalog_Receives_Only_An_Activated_Game(bool activationFails)
    {
        var catalog = new Mock<IManagedGameRegistry> { CallBase = true };
        var available = Mock.Of<IServer>(server => server.IsRunning);
        var game = Mock.Of<IManagedGame>(value => value.Id == "game");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var activationError = new InvalidOperationException("The game cannot activate.");
        var host = new Mock<IManagedGameHost>();
        host.Setup(value => value.Wake()).Returns(() =>
        {
            entered.SetResult();
            return ready.Task;
        });
        using var gate = new SemaphoreSlim(1);
        var lifecycle = new GameLifecycle(available, catalog.Object, gate, _ => game, (_, _) => host.Object);
        var runtime = new GameRuntime(available, catalog.Object, lifecycle, Mock.Of<IBattleSnapshots>());

        var starting = Task.Run(() => runtime.Start("game"));
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            catalog.Verify(value => value.Add(It.IsAny<string>(), It.IsAny<IGameHost>()), Times.Never);
        }
        finally
        {
            if (activationFails) ready.TrySetException(activationError);
            else ready.TrySetResult();
        }

        if (activationFails)
        {
            var error = await Assert.ThrowsAsync<InvalidOperationException>(() => starting.WaitAsync(TimeSpan.FromSeconds(10)));
            Assert.Same(activationError, error);
            catalog.Verify(value => value.Add(It.IsAny<string>(), It.IsAny<IGameHost>()), Times.Never);
        }
        else
        {
            Assert.Same(host.Object, await starting.WaitAsync(TimeSpan.FromSeconds(10)));
            catalog.Verify(value => value.Add("game", host.Object), Times.Once);
        }
        catalog.Setup(value => value.Contains("game")).Returns(true);
        Assert.Throws<ArgumentException>(() => runtime.Start("game"));
        host.Verify(value => value.Wake(), Times.Once);
    }

    [Fact]
    public async Task Server_Restore_Still_Uses_A_Starter_With_A_Synchronous_Contract()
    {
        var game = new Mock<IManagedGame>();
        game.SetupGet(value => value.Id).Returns("demo");
        var host = new Mock<IManagedGameHost>();
        var ready = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        host.Setup(value => value.Execute(It.IsAny<Action>())).Returns(ready.Task);
        var starter = new Mock<IGameStarter> { CallBase = true };
        starter.Setup(value => value.StartCore(game.Object)).Returns(host.Object);
        var store = new MemorySnapshotStore(new());
        store.Save("demo", "snapshot");
        var snapshots = new GameSnapshotService(Mock.Of<IServer>(), Mock.Of<IManagedGameRegistry>(),
            new SemaphoreSlim(1), _ => game.Object, starter.Object);

        var restore = snapshots.Restore(store);

        Assert.False(restore.IsCompleted);
        ready.SetResult();
        await restore.WaitAsync(TimeSpan.FromSeconds(10));
        starter.Verify(value => value.StartCore(game.Object), Times.Once);
        host.Verify(value => value.Execute(It.IsAny<Action>()), Times.Once);
    }

    [Fact]
    public async Task Rebalance_Still_Uses_A_Host_With_A_Synchronous_Relocation_Contract()
    {
        var origin = Mock.Of<IServerThread>();
        var target = Mock.Of<IServerThread>();
        var replacement = Mock.Of<IManagedGameHost>();
        var host = new Mock<IManagedGameHost> { CallBase = true };
        host.SetupGet(value => value.Id).Returns("demo");
        host.SetupGet(value => value.Thread).Returns(origin);
        host.SetupGet(value => value.State).Returns(RunningHostPhase.Instance);
        host.Setup(value => value.BeginTransfer(It.IsAny<List<IMessage>>(), 10)).ReturnsAsync("snapshot");
        var registry = new Mock<IManagedGameRegistry>();
        registry.SetupGet(value => value.Games).Returns([host.Object]);
        var game = new Mock<IManagedGame>();
        var rebalancing = new WorkerAdministration(Mock.Of<IServer>(),
            GamePlacement.Create(new SemaphoreSlim(1), registry.Object,
                _ => game.Object, (_, _) => replacement, _ => target, () => [], 10));

        await rebalancing.Rebalance().WaitAsync(TimeSpan.FromSeconds(10));

        host.Verify(value => value.Relocate(replacement), Times.Once);
        game.VerifySet(value => value.Paused = true, Times.Once);
    }

    [Fact]
    public void Transfer_Control_Can_Complete_Relocation_Through_The_Original_Contract()
    {
        var transfer = new Mock<IGameHostTransfer> { CallBase = true };
        var message = RuntimeFixture.Message("demo", 1);
        transfer.SetupGet(value => value.Buffered).Returns([message]);

        transfer.Object.CompleteRelocation(buffer =>
        {
            Assert.Same(message, Assert.Single(buffer));
            transfer.Verify(value => value.CompleteRelocation(), Times.Never);
        });

        transfer.Verify(value => value.CompleteRelocation(), Times.Once);
    }

    [Fact]
    public async Task Transfer_Control_Confirms_Activation_Before_Publishing_Placement_With_The_Original_Contract()
    {
        var transfer = new Mock<IGameHostTransfer> { CallBase = true };
        var message = RuntimeFixture.Message("demo", 1);
        transfer.SetupGet(value => value.Buffered).Returns([message]);
        var activated = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var placementChanged = false;

        var relocation = transfer.Object.ConfirmRelocation(messages =>
        {
            Assert.Same(message, Assert.Single(messages));
            return activated.Task;
        }, () => placementChanged = true);

        Assert.False(placementChanged);
        transfer.Verify(value => value.CompleteRelocation(), Times.Never);
        activated.SetResult();
        await relocation.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(placementChanged);
        transfer.Verify(value => value.CompleteRelocation(), Times.Once);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Stock_Transfer_Control_Resumes_Through_Both_Synchronous_Relocation_Methods(bool activate)
    {
        var gate = new object();
        var lifecycle = new GameHostLifecycle(gate);
        var transfer = new GameHostTransferService(lifecycle, gate, () =>
        {
            lifecycle.BeginMove();
            return Task.FromResult("snapshot");
        }, _ => Task.CompletedTask);
        var message = RuntimeFixture.Message("demo", 1);
        await transfer.Begin([message], 10);

        if (activate) transfer.CompleteRelocation(buffer => Assert.Same(message, Assert.Single(buffer)));
        else transfer.CompleteRelocation();

        Assert.Equal(RunningHostPhase.Instance, lifecycle.State);
        Assert.Empty(transfer.Buffered);
    }
}
