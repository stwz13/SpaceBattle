using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public partial class RuntimeAbstractionTests
{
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
        host.SetupGet(value => value.State).Returns(GameHostState.Running);
        host.Setup(value => value.BeginTransfer(It.IsAny<List<IMessage>>(), 10)).ReturnsAsync("snapshot");
        var registry = new Mock<IManagedGameRegistry>();
        registry.SetupGet(value => value.Games).Returns([host.Object]);
        var game = new Mock<IManagedGame>();
        var rebalancing = new GameRebalanceService(Mock.Of<IServerThreads>(), registry.Object, new SemaphoreSlim(1),
            _ => game.Object, (_, _) => replacement, _ => target, () => [], 10);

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
}
