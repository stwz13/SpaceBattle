using System.Collections.Concurrent;
using App;
using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public class ServerSnapshotTests
{
    [Fact]
    public void In_Memory_Replacement_Can_Reuse_Its_Backing_Dictionary()
    {
        var snapshots = new ConcurrentDictionary<string, string>();
        ISnapshotReplacementStore store = new MemorySnapshotStore(snapshots);
        store.Save("current", "{}");

        store.ReplaceAll(snapshots);

        Assert.Equal("current", Assert.Single(store.GameIds));
        Assert.Equal("{}", store.Load("current"));
    }

    [Fact]
    public async Task Snapshot_Command_Replaces_Previous_Generation_Without_Stale_Games()
    {
        await using var fixture = new RuntimeFixture();
        fixture.Runtime.Start("current");
        var store = fixture.Resolve<ISnapshotStore>("Snapshots.Memory");
        store.Save("old", "{}");
        var command = fixture.Resolve<SnapshotAndStopCommand>("Commands.Server.SnapshotAndStop", store);
        command.Execute();
        await command.Completion!.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(new[] { "current" }, store.GameIds);
        Assert.Throws<InvalidOperationException>(command.Execute);
    }

    [Fact]
    public async Task Single_Record_Store_Restores_Only_The_Latest_Server_Snapshot_Set()
    {
        var data = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["old"] = """{"gameId":"old","items":[],"commands":[]}"""
        };
        var store = new Mock<ISnapshotStore>();
        store.SetupGet(value => value.GameIds).Returns(() => data.Keys.ToArray());
        store.Setup(value => value.Load(It.IsAny<string>())).Returns((string key) => data[key]);
        store.Setup(value => value.Save(It.IsAny<string>(), It.IsAny<string>()))
            .Callback((string key, string snapshot) => data[key] = snapshot);
        await using var source = new RuntimeFixture();
        source.Runtime.Start("current");
        await source.Runtime.SnapshotAndStop(store.Object);
        Assert.Contains("old", data.Keys);

        await using var target = new RuntimeFixture();
        await target.Runtime.Restore(store.Object);
        Assert.Equal("current", Assert.Single(target.Runtime.Games).Id);
        store.Verify(value => value.Save(It.IsAny<string>(), It.IsAny<string>()), Times.Once);
    }

    [Fact]
    public async Task Invalid_Snapshot_Set_Does_Not_Fall_Back_To_Stale_Games()
    {
        await using var target = new RuntimeFixture();
        var store = new MemorySnapshotStore(new());
        store.Save("old", """{"gameId":"old","items":[],"commands":[]}""");
        store.Save("SpaceBattle.ServerSnapshotSet", "#!spacebattle-snapshot-set 1\nnull");

        await Assert.ThrowsAsync<FormatException>(() => target.Runtime.Restore(store));
        Assert.Empty(target.Runtime.Games);
    }

    [Fact]
    public async Task Restore_Reports_Activation_Failure_And_Releases_The_Game_Id()
    {
        var activationError = new InvalidOperationException("The restored game could not activate.");
        var fail = true;
        var activation = new Mock<IGameActivation>();
        activation.Setup(value => value.Activate()).Callback(() =>
        {
            if (fail) throw activationError;
        });
        await using var target = new RuntimeFixture(activation: _ => activation.Object);
        var store = new MemorySnapshotStore(new());
        store.Save("demo", """{"gameId":"demo","items":[],"commands":[]}""");

        var error = await Assert.ThrowsAsync<InvalidOperationException>(() =>
            target.Runtime.Restore(store).WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.Same(activationError, error);
        Assert.Empty(target.Runtime.Games);
        fail = false;
        await target.Runtime.Restore(store).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal("demo", Assert.Single(target.Runtime.Games).Id);
    }

    [Fact]
    public async Task Two_Games_Preserve_Items_And_Exactly_The_Unexecuted_Tail()
    {
        await using var source = new RuntimeFixture(1);
        var games = new[] { source.Runtime.Start("a"), source.Runtime.Start("b") };
        await Task.WhenAll(games.Select(host => host.Enqueue(() =>
            Ioc.Resolve<IGameItem>(ItemDependencies.Create, "Ship", "ship",
                new[] { KeyValuePair.Create("Fuel", (object)17) }.AsEnumerable()))));
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var blocked = games[0].Execute(() => { entered.SetResult(); release.Wait(TimeSpan.FromSeconds(10)); });
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        var store = source.Resolve<ISnapshotStore>("Snapshots.Memory");
        Task<IReadOnlyDictionary<string, string>> stopping;
        try
        {
            foreach (var index in Enumerable.Range(0, 20))
                foreach (var game in games) game.Send(RuntimeFixture.Message(game.Id, index));
            stopping = source.Runtime.SnapshotAndStop(store);
            Assert.Throws<ServerOverloadedException>(() => games[0].Send(RuntimeFixture.Message("a", 99)));
        }
        finally { release.Set(); }
        var snapshots = await stopping.WaitAsync(TimeSpan.FromSeconds(10));
        await blocked;
        Assert.Equal(2, snapshots.Count);
        Assert.False(source.Runtime.Server.IsRunning);
        await using var target = new RuntimeFixture();
        await target.Resolve<Task>("Server.Restore", store).WaitAsync(TimeSpan.FromSeconds(10));
        await Task.WhenAll(target.Runtime.Games.Select(game => game.Enqueue(() =>
            Assert.Equal(17, Ioc.Resolve<IGameWorld>(GameWorldDependencies.Context).Storage.Get("ship").GetProperty("Fuel")))));
        foreach (var id in new[] { "a", "b" })
            Assert.Equal(Enumerable.Range(0, 20), source.Seen.Concat(target.Seen).Where(entry => entry.Game == id).Select(entry => entry.Value));
        Assert.Empty(source.Errors.Handled);
        Assert.Empty(target.Errors.Handled);
    }

    [Fact]
    public async Task Failed_Save_Resumes_Games_And_Does_Not_Stop_Server()
    {
        await using var fixture = new RuntimeFixture();
        var host = fixture.Runtime.Start("a");
        await Assert.ThrowsAsync<IOException>(() => fixture.Runtime.SnapshotAndStop(new FailingStore()));
        host.Send(RuntimeFixture.Message("a", 7));
        await host.Enqueue(() => { });
        Assert.Equal(7, Assert.Single(fixture.Seen).Value);
        Assert.Equal(RunningHostPhase.Instance, host.State);
    }

    [Fact]
    public async Task Catalog_Error_During_Snapshot_Releases_The_Slot_For_A_Retry()
    {
        var catalogError = new IOException("Cannot read the game catalog.");
        var catalog = new Mock<IManagedGameRegistry>();
        catalog.SetupSequence(value => value.Games).Throws(catalogError).Returns([]);
        var server = new Mock<IServer>();
        server.Setup(value => value.SoftStop()).Returns(Task.CompletedTask);
        using var lifecycle = new SemaphoreSlim(1);
        var snapshots = new GameSnapshotService(server.Object, catalog.Object, lifecycle,
            _ => throw new InvalidOperationException(), Mock.Of<IGameStarter>());
        var runtime = new GameRuntime(server.Object, catalog.Object, Mock.Of<IGameLifecycle>(), snapshots);
        var store = new MemorySnapshotStore(new());

        var error = await Assert.ThrowsAsync<IOException>(() => runtime.SnapshotAndStop(store));

        Assert.Same(catalogError, error);
        server.Verify(value => value.SoftStop(), Times.Never);
        Assert.Empty(await runtime.SnapshotAndStop(store).WaitAsync(TimeSpan.FromSeconds(5)));
        server.Verify(value => value.SoftStop(), Times.Once);
    }

    [Fact]
    public async Task Snapshot_Waits_For_Pending_Pauses_Before_Rolling_Back_A_Synchronous_Host_Error()
    {
        var hostError = new IOException("The second host refused to pause.");
        var paused = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        var firstState = RunningHostPhase.Instance;
        var first = new Mock<IManagedGameHost>();
        first.SetupGet(value => value.State).Returns(() => firstState);
        first.Setup(value => value.PauseAndSnapshot()).Returns(async () =>
        {
            var snapshot = await paused.Task.WaitAsync(TimeSpan.FromSeconds(10));
            firstState = MovingHostPhase.Instance;
            return snapshot;
        });
        first.Setup(value => value.Resume()).Returns(() =>
        {
            firstState = RunningHostPhase.Instance;
            return Task.CompletedTask;
        });
        var second = new Mock<IManagedGameHost>();
        second.SetupGet(value => value.State).Returns(RunningHostPhase.Instance);
        second.Setup(value => value.PauseAndSnapshot()).Throws(hostError);
        var catalog = new Mock<IManagedGameRegistry>();
        catalog.SetupGet(value => value.Games).Returns([first.Object, second.Object]);
        var server = new Mock<IServer>();
        server.SetupGet(value => value.IsRunning).Returns(true);
        using var lifecycle = new SemaphoreSlim(1);
        var snapshots = new GameSnapshotService(server.Object, catalog.Object, lifecycle,
            _ => throw new InvalidOperationException(), Mock.Of<IGameStarter>());
        var runtime = new GameRuntime(server.Object, catalog.Object, Mock.Of<IGameLifecycle>(), snapshots);
        var store = new MemorySnapshotStore(new());

        var saving = runtime.SnapshotAndStop(store);
        try { Assert.False(saving.IsCompleted); }
        finally { paused.TrySetResult("first snapshot"); }

        var error = await Assert.ThrowsAsync<IOException>(() => saving.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Same(hostError, error);
        first.Verify(value => value.Resume(), Times.Once);
        Assert.Equal(RunningHostPhase.Instance, firstState);
        Assert.Empty(store.GameIds);
        server.Verify(value => value.SoftStop(), Times.Never);
    }

    [Fact]
    public async Task Restore_Waits_For_Pending_Starts_After_A_Synchronous_Starter_Error()
    {
        var activationError = new IOException("The second game could not start.");
        var ready = new TaskCompletionSource<IManagedGameHost>(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = Mock.Of<IManagedGame>(game => game.Id == "first");
        var second = Mock.Of<IManagedGame>(game => game.Id == "second");
        var starter = new Mock<IGameStarter>();
        starter.Setup(value => value.StartCoreAsync(first)).Returns(ready.Task);
        starter.Setup(value => value.StartCoreAsync(second)).Throws(activationError);
        using var lifecycle = new SemaphoreSlim(1);
        var snapshots = new GameSnapshotService(Mock.Of<IServer>(), Mock.Of<IManagedGameRegistry>(),
            lifecycle, name => name == "first" ? first : second, starter.Object);
        var store = new Mock<ISnapshotStore>();
        store.SetupGet(value => value.GameIds).Returns(["first", "second"]);
        store.Setup(value => value.Load(It.IsAny<string>())).Returns((string name) => name);

        var restoring = snapshots.Restore(store.Object);
        try { Assert.Equal(0, lifecycle.CurrentCount); }
        finally { ready.TrySetResult(Mock.Of<IManagedGameHost>()); }

        var error = await Assert.ThrowsAsync<IOException>(() => restoring.WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.Same(activationError, error);
        Assert.Equal(1, lifecycle.CurrentCount);
    }

    [Fact]
    public async Task Registrations_Start_An_Already_Restored_Game_And_Validate_Arguments()
    {
        await using var fixture = new RuntimeFixture();
        var game = fixture.Resolve<IGame>(SerializationDependencies.Restore,
            "{\"gameId\":\"a\",\"items\":[],\"commands\":[{\"type\":\"message\",\"gameId\":\"a\",\"command\":\"Record\",\"args\":3}]}");
        var host = fixture.Resolve<ManagedGameHost>("Games.StartRestored", game);
        await host.Enqueue(() => { });
        Assert.Equal(3, Assert.Single(fixture.Seen).Value);
        Assert.Throws<ArgumentException>(() => fixture.Resolve<object>("Games.StartRestored", "a"));
        Assert.Throws<ArgumentException>(() => fixture.Resolve<object>("Server.SnapshotAndStop"));
        Assert.Throws<ArgumentException>(() => fixture.Resolve<object>("Server.Restore"));
    }

    private sealed class FailingStore : ISnapshotStore
    {
        public IReadOnlyCollection<string> GameIds => [];
        public void Save(string gameId, string json) => throw new IOException("disk full");
        public string Load(string gameId) => throw new KeyNotFoundException();
    }
}
