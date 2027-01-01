using SpaceBattle.Lib;
using Moq;

namespace SpaceBattle.Tests;

public sealed class SharedGameTests
{
    [Fact]
    public void Extension_requires_a_worker_host() =>
        Assert.Throws<ArgumentNullException>(() => new SharedWorkerExtension(null!));

    [Fact]
    public async Task Extension_controls_both_initial_placement_and_rebalance_and_owns_the_store()
    {
        await using var workers = new WorkerHost(2, 8, 8);
        var bridge = new SharedWorkerExtension(new WorkerAccess(workers));
        var router = new Mock<IRouter<ICommandTarget>>();
        var store = new MemorySnapshotStore(new());
        var module = new Mock<IBattleExtension>();
        module.Setup(m => m.Configure(It.IsAny<BattleExtensionRegistration>()))
            .Callback<BattleExtensionRegistration>(registration =>
            {
                registration.UseGameRouting((_, _) => router.Object);
                registration.AfterCommands(_ => IoCRegistrar.Register(RuntimeServiceDependencies.SnapshotStore, _ => store));
            });
        var options = new BattleOptions { Placement = { LoadTolerance = 0 } };
        var app = BattleComposition.Create(bridge, options, null, null, null, [bridge, module.Object],
            GameInputFacade.Default, null, _ => Mock.Of<IPlayerTokenValidator>());
        Assert.Same(store, app.Store);
        app.Runtime.Server.Start();
        try
        {
            var targets = app.Runtime.Server.Targets;
            router.SetupSequence(r => r.Route("move")).Returns(targets[0].Thread).Returns(targets[1].Thread);
            var game = app.Runtime.Start("move");
            Assert.Same(targets[0].Thread, game.Thread);
            await workers.Rebalance().WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Same(targets[1].Thread, game.Thread);
            router.Verify(r => r.Route("move"), Times.Exactly(2));
        }
        finally { await app.Runtime.Server.SoftStop(); }
    }

    [Theory]
    [InlineData(null)]
    [InlineData(0.5)]
    public async Task Shared_game_uses_host_workers_without_topology_authority(double? tolerance)
    {
        await using var workers = new WorkerHost(1, 8, 8);
        var bridge = new SharedWorkerExtension(new WorkerAccess(workers));
        var options = new BattleOptions();
        options.Placement.LoadTolerance = tolerance;
        var app = BattleComposition.Create(bridge, options, null, null, null, [bridge],
            GameInputFacade.Default, null, _ => Mock.Of<IPlayerTokenValidator>());
        Assert.False(app.Runtime.Server is IServerThreads);
        Assert.False(app.Runtime.Server is IServerThreadRemoval);
        Assert.Equal(1, app.Runtime.Server.ThreadCount);
        Assert.NotNull(bridge.Registry);
        Assert.Equal(1, bridge.Lifecycle.CurrentCount);
        Assert.False(app.Runtime.Server.IsRunning);
        app.Runtime.Server.Start();
        var id = await workers.Workers.Run("key", () => Environment.CurrentManagedThreadId, default);
        var game = app.Runtime.Start("key");
        Assert.Same(Assert.Single(app.Runtime.Server.Targets).Thread, game.Thread);
        Assert.False(game.Thread is IServerThread);
        var actual = 0;
        await game.Enqueue(() => actual = Environment.CurrentManagedThreadId).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(id, actual);
        await bridge.Lifecycle.WaitAsync();
        try { Assert.Throws<ServerOverloadedException>(() => workers.AddWorker()); }
        finally { bridge.Lifecycle.Release(); }
        Assert.Equal(2, workers.AddWorker());
        Assert.Equal(2, app.Runtime.Server.ThreadCount);
        await game.Enqueue(() => actual = Environment.CurrentManagedThreadId).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(id, actual);
        var added = app.Runtime.Server.Targets[1].Thread;
        var routing = workers.Attach(Mock.Of<IExceptionHandler>());
        var key = Enumerable.Range(0, 4096).Select(i => $"session-{i}")
            .First(k => routing.Find(k).ThreadId == added.ThreadId);
        Assert.Same(added, app.Runtime.Start(key).Thread);
        await routing.SoftStop();
        await workers.Rebalance().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(1, bridge.Lifecycle.CurrentCount);
        await app.Runtime.Server.SoftStop().WaitAsync(TimeSpan.FromSeconds(5));
    }

    [Fact]
    public async Task Removal_rejects_busy_session_then_preserves_command_order_on_survivor()
    {
        await using var workers = new WorkerHost(3, 32, 64);
        var bridge = new SharedWorkerExtension(new WorkerAccess(workers));
        var app = BattleComposition.Create(bridge, new BattleOptions(), null, null, null, [bridge],
            GameInputFacade.Default, null, _ => Mock.Of<IPlayerTokenValidator>());
        await app.Start();
        try
        {
            var game = app.Runtime.Start("ordered");
            var target = app.Runtime.Server.Targets.Single(entry => entry.Thread == game.Thread);
            var seen = new List<int>();
            await game.Enqueue(() => seen.Add(1));
            await bridge.Lifecycle.WaitAsync();
            try { await Assert.ThrowsAsync<ServerOverloadedException>(() => workers.RemoveWorker(target.Id)); }
            finally { bridge.Lifecycle.Release(); }
            Assert.Equal(3, app.Runtime.Server.ThreadCount);
            await game.Enqueue(() => seen.Add(2));
            Assert.Equal(2, await workers.RemoveWorker(target.Id).WaitAsync(TimeSpan.FromSeconds(5)));
            var moved = app.Runtime.Games.Single(g => g.Id == "ordered");
            Assert.NotSame(target.Thread, moved.Thread);
            await moved.Enqueue(() => seen.Add(3)).WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal([1, 2, 3], seen);
        }
        finally { await app.Stop(); }
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Checkpoint_resumes_a_paused_owner_even_after_snapshot_failure(bool fail)
    {
        using var gate = new SemaphoreSlim(1, 1);
        var game = new Mock<IManagedGameHost>();
        var state = RunningHostPhase.Instance;
        game.SetupGet(g => g.State).Returns(() => state);
        game.Setup(g => g.PauseAndSnapshot()).Returns(() =>
        {
            Assert.Equal(0, gate.CurrentCount);
            state = MovingHostPhase.Instance;
            return fail ? Task.FromException<string>(new IOException()) : Task.FromResult("state");
        });
        game.Setup(g => g.Resume()).Returns(() => { state = RunningHostPhase.Instance; return Task.CompletedTask; });
        var games = new Mock<IManagedGameRegistry>();
        games.Setup(g => g.FindManaged("demo")).Returns(game.Object);
        var capture = new LiveGameCheckpoint(games.Object, gate);
        if (fail) await Assert.ThrowsAsync<IOException>(() => capture.Capture("demo"));
        else Assert.Equal("state", await capture.Capture("demo"));
        Assert.Equal(RunningHostPhase.Instance, state);
        Assert.Equal(1, gate.CurrentCount);
        game.Verify(g => g.Resume(), Times.Once);
    }

    [Fact]
    public async Task Already_moving_or_unpaused_games_do_not_receive_a_foreign_resume()
    {
        using var gate = new SemaphoreSlim(1, 1);
        var game = new Mock<IManagedGameHost>();
        var games = new Mock<IManagedGameRegistry>();
        games.Setup(g => g.FindManaged("demo")).Returns(game.Object);
        var capture = new LiveGameCheckpoint(games.Object, gate);
        game.SetupGet(g => g.State).Returns(MovingHostPhase.Instance);
        await Assert.ThrowsAsync<InvalidOperationException>(() => capture.Capture("demo"));
        game.SetupGet(g => g.State).Returns(RunningHostPhase.Instance);
        game.Setup(g => g.PauseAndSnapshot()).Throws(new IOException());
        await Assert.ThrowsAsync<IOException>(() => capture.Capture("demo"));
        game.Verify(g => g.Resume(), Times.Never);
        Assert.Equal(1, gate.CurrentCount);
        Assert.Throws<ArgumentNullException>(() => new LiveGameCheckpoint(null!, gate));
        Assert.Throws<ArgumentNullException>(() => new LiveGameCheckpoint(games.Object, null!));
    }
}
