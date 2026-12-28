using System.Collections.Concurrent;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public partial class RuntimeAbstractionTests
{
    [Fact]
    public async Task Runtime_Starts_And_Snapshots_Custom_Game_Host_And_Replacement_Store()
    {
        var server = new Mock<IServer>();
        server.SetupGet(value => value.IsRunning).Returns(true);
        server.Setup(value => value.SoftStop()).Returns(Task.CompletedTask);
        var game = new Mock<IManagedGame>();
        game.SetupGet(value => value.Id).Returns("custom");
        var host = new Mock<IManagedGameHost>();
        host.SetupGet(value => value.Id).Returns("custom");
        host.SetupGet(value => value.State).Returns(GameHostState.Running);
        host.Setup(value => value.Wake()).Returns(Task.CompletedTask);
        host.Setup(value => value.PauseAndSnapshot()).ReturnsAsync("custom snapshot");
        var store = new Mock<ISnapshotReplacementStore>();
        var registry = new ManagedGameRegistry(new ConcurrentDictionary<string, IGameHost>());
        var gate = new SemaphoreSlim(1, 1);
        var lifecycle = new GameLifecycle(server.Object, registry, gate, _ => game.Object, (_, _) => host.Object);
        IGameRuntime runtime = new GameRuntime(server.Object, registry, lifecycle,
            new GameSnapshotService(server.Object, registry, gate, _ => game.Object, lifecycle));
        Assert.Same(host.Object, runtime.Start("custom"));
        Assert.Same(host.Object, Assert.Single(runtime.Games));
        var snapshots = await runtime.SnapshotAndStop(store.Object);
        Assert.Equal("custom snapshot", snapshots["custom"]);
        store.Verify(value => value.ReplaceAll(It.Is<IReadOnlyDictionary<string, string>>(items => items["custom"] == "custom snapshot")), Times.Once);
        host.Verify(value => value.Wake(), Times.Once);
        host.Verify(value => value.MarkStopped(), Times.Once);
        server.Verify(value => value.SoftStop(), Times.Once);
    }

    [Fact]
    public async Task Snapshot_Command_Uses_Only_Snapshot_Contract_And_Preserves_Completion()
    {
        var snapshots = new Mock<IServerSnapshots>();
        var store = new Mock<ISnapshotStore>();
        var pending = new TaskCompletionSource<IReadOnlyDictionary<string, string>>();
        snapshots.Setup(value => value.SnapshotAndStop(store.Object)).Returns(pending.Task);
        var command = new SnapshotAndStopCommand(snapshots.Object, store.Object);
        command.Execute();
        Assert.Same(pending.Task, command.Completion);
        Assert.Throws<InvalidOperationException>(command.Execute);
        pending.SetResult(new Dictionary<string, string> { ["a"] = "snapshot" });
        Assert.Equal("snapshot", (await command.Completion!)["a"]);
        snapshots.Verify(value => value.SnapshotAndStop(store.Object), Times.Once);
    }

    [Fact]
    public async Task Explicit_Composition_Uses_The_Provided_Runtime_Capabilities()
    {
        var server = Mock.Of<IServer>();
        var registry = Mock.Of<IManagedGameRegistry>();
        var lifecycle = Mock.Of<IGameLifecycle>();
        var snapshots = Mock.Of<IServerSnapshots>();
        var basic = new GameRuntime(server, registry, lifecycle, snapshots);
        var target = Mock.Of<IRemoteServer>();
        await Assert.ThrowsAsync<InvalidOperationException>(() => basic.Transfer("demo", target));
        await Assert.ThrowsAsync<InvalidOperationException>(basic.Rebalance);
        await Assert.ThrowsAsync<InvalidOperationException>(() => basic.RemoveThread("retired"));

        var transfers = new Mock<IGameTransferService>();
        transfers.Setup(service => service.Transfer("demo", target)).Returns(Task.CompletedTask);
        var rebalancing = new Mock<IGameRebalanceService>();
        rebalancing.Setup(service => service.Rebalance()).Returns(Task.CompletedTask);
        var removal = new Mock<IThreadRemoval>();
        removal.Setup(service => service.RemoveThread("retired")).Returns(Task.CompletedTask);
        IGameRuntime runtime = new GameRuntime(server, registry, lifecycle, snapshots,
            transfers.Object, rebalancing.Object, removal.Object);

        await runtime.Transfer("demo", target);
        await runtime.Rebalancing!.Rebalance();
        await runtime.ThreadRemoval!.RemoveThread("retired");
        transfers.Verify(service => service.Transfer("demo", target), Times.Once);
        rebalancing.Verify(service => service.Rebalance(), Times.Once);
        removal.Verify(service => service.RemoveThread("retired"), Times.Once);
    }
}
