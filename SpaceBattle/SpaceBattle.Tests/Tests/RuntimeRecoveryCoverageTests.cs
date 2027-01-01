using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class RuntimeRecoveryCoverageTests
{
    [Fact]
    public void Finishing_A_Priority_Queue_Twice_Does_Not_Add_A_Second_Completion_Signal()
    {
        using var available = new SemaphoreSlim(0, 1);
        var queue = new PriorityCommandQueue(1, new object(), available, new());

        queue.CompleteAdding();
        queue.CompleteAdding();

        Assert.Equal(1, available.CurrentCount);
        Assert.Empty(queue.Consume());
    }

    [Fact]
    public void Transaction_Journal_Rejects_A_Missing_Undo_Action()
    {
        var journal = Assert.IsAssignableFrom<ITransactionUndo>(
            ExtensionDependencyBranchTests.CreateLib("TransactionJournal", []));

        Assert.Throws<ArgumentNullException>("undo", () => journal.Record(null!));
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task A_Terminal_Host_Rejects_Wake_Resume_And_Snapshot(bool moved)
    {
        var state = moved ? MovedHostPhase.Instance : StoppedHostPhase.Instance;
        var host = CreateHost(state, Mock.Of<IServerThread>(), (_, _) =>
            throw new InvalidOperationException("The terminal host scheduled work."));

        var wake = Assert.Throws<InvalidOperationException>(() => { _ = host.Wake(); });
        var resume = await Assert.ThrowsAsync<InvalidOperationException>(host.Resume);
        var snapshot = await Assert.ThrowsAsync<InvalidOperationException>(host.PauseAndSnapshot);

        Assert.Contains("no longer belongs", wake.Message);
        Assert.Contains("no longer belongs", resume.Message);
        Assert.Contains("not running", snapshot.Message);
    }

    [Fact]
    public async Task Waking_On_The_Owning_Thread_Uses_The_Current_Turn()
    {
        var threadId = Environment.CurrentManagedThreadId;
        var thread = Mock.Of<IServerThread>(value => value.ThreadId == threadId);
        var invoked = false;
        var host = CreateHost(RunningHostPhase.Instance, thread, (_, _) =>
            throw new InvalidOperationException("Wake attempted to schedule work on its current thread."),
            _ => invoked = true);

        await host.Wake();

        Assert.True(invoked);
    }

    private static ManagedGameHost CreateHost(IHostPhase state, IServerThread thread,
        Func<ICommandTarget, Action, Task> invoke, Action<IGameRunner>? wake = null)
    {
        var scope = new Mock<IGameScope>();
        scope.Setup(value => value.Enter()).Returns(Mock.Of<IDisposable>());
        var game = new Mock<IManagedGame>();
        game.SetupGet(value => value.Scope).Returns(scope.Object);
        game.SetupGet(value => value.Pending).Returns(Array.Empty<ICommand>());
        var lifecycle = Mock.Of<IGameHostLifecycle>(value => value.State == state);
        return new ManagedGameHost(game.Object, thread, Mock.Of<IGameRunner>(), new object(),
            (_, _) => new EmptyCommand(), invoke, (_, _) => new EmptyCommand(),
            (_, _, _) => Task.CompletedTask, wake ?? (_ => { }), lifecycle);
    }

    [Fact]
    public async Task A_Game_Cannot_Be_Relocated_Or_Accept_New_Orders_During_Confirmation()
    {
        var gate = new object();
        var lifecycle = new GameHostLifecycle(gate);
        var transfer = new GameHostTransferService(lifecycle, gate, () =>
        {
            lifecycle.BeginMove();
            return Task.FromResult("snapshot");
        }, _ => Task.CompletedTask);
        Assert.Equal("snapshot", await transfer.Begin([], 3));
        var order = RuntimeFixture.Message("demo", 1);
        Assert.True(transfer.TrySend(order));
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var confirmation = transfer.ConfirmRelocation(buffered =>
        {
            Assert.Same(order, Assert.Single(buffered));
            return release.Task;
        }, () => { });

        try
        {
            Assert.Throws<ServerOverloadedException>(() => transfer.TrySend(RuntimeFixture.Message("demo", 2)));
            Assert.Throws<InvalidOperationException>(transfer.CompleteRelocation);
            Assert.Equal(MovingHostPhase.Instance, lifecycle.State);
        }
        finally { release.SetResult(); }
        await confirmation.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(RunningHostPhase.Instance, lifecycle.State);
        Assert.Empty(transfer.Buffered);
    }

    [Fact]
    public async Task Snapshot_waits_for_registered_activation_without_blocking_the_worker()
    {
        var timeout = TimeSpan.FromSeconds(10);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var started = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        var activation = new Mock<IGameActivation>();
        activation.Setup(a => a.SuspendAsync()).Returns(() =>
        {
            started.SetResult(Environment.CurrentManagedThreadId);
            return release.Task;
        });
        await using var fixture = new RuntimeFixture(1, activation: _ => activation.Object);
        var host = fixture.Runtime.Start("demo");
        var neighbour = fixture.Runtime.Start("neighbour");
        var snapshot = host.PauseAndSnapshot();
        try
        {
            Assert.Equal(host.Thread.ThreadId, await started.Task.WaitAsync(timeout));
            await neighbour.Enqueue(() => Assert.Equal(host.Thread.ThreadId, Environment.CurrentManagedThreadId))
                .WaitAsync(timeout);
            Assert.False(snapshot.IsCompleted);
        }
        finally { release.TrySetResult(); }
        Assert.NotEmpty(await snapshot.WaitAsync(timeout));
    }

    [Fact]
    public async Task Failed_cleanup_prevents_snapshot_delivery()
    {
        var failure = new IOException("Session close failed.");
        var activation = new Mock<IGameActivation>();
        activation.Setup(a => a.SuspendAsync()).Returns(Task.FromException(failure));
        await using var fixture = new RuntimeFixture(1, activation: _ => activation.Object);
        var host = fixture.Runtime.Start("demo");

        var error = await Assert.ThrowsAsync<IOException>(() => host.PauseAndSnapshot().WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.Same(failure, error);
        Assert.True(host.Game.Paused);
    }

    [Fact]
    public async Task Waking_A_Suspended_Game_Preserves_Its_Pause_If_Activation_Fails()
    {
        var activation = new Mock<IGameActivation>();
        await using var fixture = new RuntimeFixture(1, activation: _ => activation.Object);
        var host = Assert.IsAssignableFrom<IManagedGameHost>(fixture.Runtime.Start("demo"));
        await host.PauseAndSnapshot();
        var failure = new InvalidOperationException("activation failed");
        activation.Setup(value => value.Activate()).Throws(failure);

        Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(host.Resume));
        Assert.True(host.Game.Paused);
        Assert.Equal(MovingHostPhase.Instance, host.State);

        activation.Setup(value => value.Activate());
        await host.Resume();
        Assert.False(host.Game.Paused);
        Assert.Equal(RunningHostPhase.Instance, host.State);
        activation.Verify(value => value.SuspendAsync(), Times.Once());
    }

    [Fact]
    public void Committing_A_Move_Without_An_Active_Transfer_Does_Not_Contact_The_Destination()
    {
        var gate = new object();
        var lifecycle = new GameHostLifecycle(gate);
        var service = new GameHostTransferService(lifecycle, gate, () => Task.FromResult("{}"), _ => Task.CompletedTask);
        var arrival = new Mock<IGameArrival>(MockBehavior.Strict);
        var destination = new Mock<IRemoteServer>(MockBehavior.Strict);
        lifecycle.BeginMove();

        Assert.Throws<InvalidOperationException>(lifecycle.BeginMove);
        Assert.False(service.TrySend(RuntimeFixture.Message("demo", 1)));
        var error = Assert.Throws<InvalidOperationException>(() => service.Commit(arrival.Object, destination.Object));

        Assert.Contains("no active transfer", error.Message);
        Assert.Equal(MovingHostPhase.Instance, lifecycle.State);
        arrival.VerifyNoOtherCalls();
        destination.VerifyNoOtherCalls();
    }

    [Fact]
    public void A_Registered_Basic_Host_Can_Be_Resolved_Without_Exposing_Managed_Operations()
    {
        var registry = new ManagedGameRegistry(new());
        var host = Mock.Of<IGameHost>();
        registry.Add("basic", host);

        Assert.Same(host, registry.Find("basic"));
        Assert.Empty(registry.Games);
        Assert.Throws<InvalidOperationException>(() => registry.FindManaged("basic"));
        Assert.Throws<ArgumentNullException>("hosts", () => new ManagedGameRegistry(null!));
    }
}
