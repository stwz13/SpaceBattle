using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public class GameTransferFailureTests
{
    [Fact]
    public async Task Activation_rechecks_ownership_and_contention_after_network_delay()
    {
        await using var target = new RuntimeFixture();
        GameTransferTests.Configure(target);
        var arrival = await target.Runtime.Receive(EmptyGame);
        var gate = target.Resolve<SemaphoreSlim>(RuntimeServiceDependencies.Lifecycle);
        await gate.WaitAsync();
        try
        {
            Assert.Throws<ServerOverloadedException>(() => arrival.Commit([]));
            await Assert.ThrowsAsync<ServerOverloadedException>(() => target.Runtime.Receive(EmptyGame));
            await Assert.ThrowsAsync<ServerOverloadedException>(() => target.Runtime.Transfer("game", Mock.Of<IRemoteServer>()));
        }
        finally { gate.Release(); }
        var existing = target.Runtime.Start("game");
        Assert.Throws<TransferConflictException>(() => arrival.Commit([]));
        arrival.Abort();
        Assert.Same(existing, target.Runtime.Find("game"));
    }

    [Fact]
    public async Task Busy_lifecycle_rejects_start_without_publishing_or_releasing_another_operations_gate()
    {
        await using var target = new RuntimeFixture();
        var gate = target.Resolve<SemaphoreSlim>(RuntimeServiceDependencies.Lifecycle);
        Assert.True(await gate.WaitAsync(TimeSpan.FromSeconds(5)));
        try
        {
            Assert.Throws<ServerOverloadedException>(() => target.Runtime.Start("busy"));
            Assert.Empty(target.Runtime.Games);
            Assert.Equal(0, gate.CurrentCount);
        }
        finally { gate.Release(); }

        Assert.Equal("busy", target.Runtime.Start("busy").Id);
        Assert.Single(target.Runtime.Games);
    }

    private const string EmptyGame = "{\"gameId\":\"game\",\"items\":[],\"commands\":[]}";

    [Fact]
    public async Task Full_Transfer_Buffer_Rejects_Only_Excess_Message_And_Rollback_Preserves_Order()
    {
        await using var source = new RuntimeFixture();
        using (source.Scope.Enter()) new RegisterIoCDependencyGameTransfer(2).Execute();
        var host = source.Runtime.Start("game");
        var remote = new GameTransferTests.GatedRemote(null);
        var transferring = source.Runtime.Transfer("game", remote);
        await remote.Entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
        try
        {
            host.Send(RuntimeFixture.Message("game", 1));
            host.Send(RuntimeFixture.Message("game", 2));
            Assert.Throws<ServerOverloadedException>(() => host.Send(RuntimeFixture.Message("game", 3)));
            await Assert.ThrowsAsync<InvalidOperationException>(() => host.Enqueue(() => { }));
            // Network latency fences this instance, not the whole worker pool.
            var other = source.Runtime.Start("other");
            await other.Enqueue(() => { }).WaitAsync(TimeSpan.FromSeconds(5));
            await Assert.ThrowsAsync<TransferConflictException>(() => source.Runtime.Transfer("game", remote));
            await Assert.ThrowsAsync<TransferConflictException>(() => source.Runtime.Receive(EmptyGame));
        }
        finally { remote.Release.TrySetResult(); }
        await Assert.ThrowsAsync<IOException>(() => transferring);
        host.Send(RuntimeFixture.Message("game", 4));
        await host.Enqueue(() => { });
        Assert.Equal(new[] { 1, 2, 4 }, source.Seen.Select(entry => entry.Value));
        Assert.Equal(RunningHostPhase.Instance, host.State);
        Assert.Empty(source.Errors.Handled);
    }

    [Fact]
    public async Task Failed_Commit_Aborts_Arrival_And_Resumes_Buffered_Source()
    {
        await using var source = new RuntimeFixture();
        GameTransferTests.Configure(source);
        var host = source.Runtime.Start("game");
        var aborted = 0;
        var arrival = new GameArrival(new object(), _ => throw new IOException("Cannot publish target."), () => aborted++);
        var remote = new Mock<IRemoteServer>();
        remote.Setup(value => value.Receive(It.IsAny<string>())).Returns(() =>
        {
            host.Send(RuntimeFixture.Message("game", 7));
            return Task.FromResult<IGameArrival>(arrival);
        });
        await Assert.ThrowsAsync<IOException>(() => source.Runtime.Transfer("game", remote.Object));
        await host.Enqueue(() => { });
        Assert.Equal(1, aborted);
        Assert.False(arrival.IsCommitted);
        Assert.Equal(7, Assert.Single(source.Seen).Value);
        Assert.Equal(RunningHostPhase.Instance, host.State);
    }

    [Fact]
    public async Task Destination_Activation_Failure_Is_Reported_And_Leaves_The_Source_Running()
    {
        var activationError = new IOException("Destination activation failed.");
        var activation = new Mock<IGameActivation>();
        activation.Setup(value => value.Activate()).Throws(activationError);
        await using var source = new RuntimeFixture();
        await using var target = new RuntimeFixture(activation: _ => activation.Object);
        GameTransferTests.Configure(source);
        GameTransferTests.Configure(target);
        var host = source.Runtime.Start("game");

        var error = await Assert.ThrowsAsync<IOException>(() => source.Runtime.Transfer("game", target.Runtime)
            .WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.Same(activationError, error);
        Assert.Empty(target.Runtime.Games);
        Assert.Equal(RunningHostPhase.Instance, host.State);
        host.Send(RuntimeFixture.Message("game", 7));
        await host.Enqueue(() => { }).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(7, Assert.Single(source.Seen).Value);
    }

    [Fact]
    public async Task Failed_Remote_Abort_Still_Resumes_The_Source_And_Reports_Both_Failures()
    {
        await using var fixture = new RuntimeFixture();
        GameTransferTests.Configure(fixture);
        var host = fixture.Runtime.Start("game");
        var commitError = new IOException("Cannot publish target.");
        var abortError = new IOException("Cannot reach target to abort.");
        var arrival = new GameArrival(new object(), _ => throw commitError, () => throw abortError);
        var remote = new Mock<IRemoteServer>();
        remote.Setup(value => value.Receive(It.IsAny<string>())).Returns(() =>
        {
            host.Send(RuntimeFixture.Message("game", 7));
            return Task.FromResult<IGameArrival>(arrival);
        });

        var error = await Record.ExceptionAsync(() =>
            fixture.Runtime.Transfer("game", remote.Object).WaitAsync(TimeSpan.FromSeconds(10)));

        Assert.Equal(RunningHostPhase.Instance, host.State);
        host.Send(RuntimeFixture.Message("game", 8));
        await host.Enqueue(() => { }).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(new[] { 7, 8 }, fixture.Seen.Select(entry => entry.Value));
        Assert.Equal(new[] { commitError, abortError }, Assert.IsType<AggregateException>(error).InnerExceptions);
        Assert.Equal("next", fixture.Runtime.Start("next").Id);
    }

    [Fact]
    public async Task A_Reentrant_Send_During_Commit_Is_Rejected_Without_Losing_Buffered_Orders()
    {
        await using var fixture = new RuntimeFixture();
        var host = fixture.Runtime.Start("game");
        var destination = Mock.Of<IRemoteServer>();
        var arrival = new GameArrival(new object(), buffer =>
        {
            Assert.Single(buffer);
            Assert.Throws<ServerOverloadedException>(() => host.Send(RuntimeFixture.Message("game", 8)));
            throw new IOException("The destination did not commit.");
        }, () => { });
        Assert.Throws<InvalidOperationException>(() => host.CommitTransfer(arrival, destination));
        await host.BeginTransfer([], 2).WaitAsync(TimeSpan.FromSeconds(10));
        host.Send(RuntimeFixture.Message("game", 7));

        Assert.Throws<IOException>(() => host.CommitTransfer(arrival, destination));
        await host.CancelTransfer().WaitAsync(TimeSpan.FromSeconds(10));
        await host.Enqueue(() => { }).WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(7, Assert.Single(fixture.Seen).Value);
    }

    [Fact]
    public async Task Aborted_Arrival_Is_Invisible_And_Releases_Target_For_A_New_Transfer()
    {
        await using var target = new RuntimeFixture();
        GameTransferTests.Configure(target);
        var aborted = await target.Runtime.Receive(EmptyGame);
        Assert.Throws<KeyNotFoundException>(() => target.Runtime.Find("game"));
        await Assert.ThrowsAsync<ServerOverloadedException>(() => target.Runtime.Receive(EmptyGame));
        Assert.Equal("independent", target.Runtime.Start("independent").Id);
        aborted.Abort();
        aborted.Abort();
        Assert.Throws<InvalidOperationException>(() => aborted.Commit([]));
        var accepted = await target.Runtime.Receive(EmptyGame);
        accepted.Commit([RuntimeFixture.Message("game", 5)]);
        accepted.Commit([RuntimeFixture.Message("game", 99)]);
        accepted.Abort();
        var host = Assert.IsType<ManagedGameHost>(target.Runtime.Find("game"));
        await host.Enqueue(() => { });
        Assert.True(accepted.IsCommitted);
        Assert.Equal(5, Assert.Single(target.Seen).Value);
        Assert.Equal("next", target.Runtime.Start("next").Id);
    }

    [Fact]
    public async Task Incoming_Game_Is_Published_Only_After_Activation()
    {
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var activation = new Mock<IGameActivation>();
        activation.Setup(value => value.Activate()).Callback(() =>
        {
            entered.SetResult();
            Assert.True(release.Wait(TimeSpan.FromSeconds(10)));
        });
        await using var target = new RuntimeFixture(activation: _ => activation.Object);
        GameTransferTests.Configure(target);
        var arrival = await target.Runtime.Receive(EmptyGame);
        var committing = Task.Run(() => arrival.Commit([RuntimeFixture.Message("game", 7)]));
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            Assert.Throws<KeyNotFoundException>(() => target.Runtime.Find("game"));
            Assert.Throws<KeyNotFoundException>(() => target.Runtime.Send(RuntimeFixture.Message("game", 99)));
            Assert.Empty(target.Runtime.Games);
            Assert.False(target.Runtime.Remove("game"));
            Assert.Throws<ArgumentException>(() => target.Runtime.Add("game", Mock.Of<IGameHost>()));
        }
        finally { release.Set(); }

        await committing.WaitAsync(TimeSpan.FromSeconds(10));
        var host = Assert.IsAssignableFrom<IManagedGameHost>(target.Runtime.Find("game"));
        target.Runtime.Send(RuntimeFixture.Message("game", 8));
        await host.Enqueue(() => { }).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(arrival.IsCommitted);
        Assert.Equal(new[] { 7, 8 }, target.Seen.Select(entry => entry.Value));
    }

    [Fact]
    public async Task A_Send_During_Remote_Confirmation_Is_Rejected_Without_Waiting_For_The_Transport()
    {
        await using var fixture = new RuntimeFixture();
        GameTransferTests.Configure(fixture);
        var host = fixture.Runtime.Start("game");
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var arrival = new GameArrival(new object(), buffer =>
        {
            Assert.Equal(7, Assert.Single(buffer).Args.GetInt32());
            entered.SetResult();
            Assert.True(release.Wait(TimeSpan.FromSeconds(10)));
        }, () => { });
        var remote = new Mock<IRemoteServer>();
        remote.Setup(value => value.Receive(It.IsAny<string>())).Returns(() =>
        {
            host.Send(RuntimeFixture.Message("game", 7));
            return Task.FromResult<IGameArrival>(arrival);
        });
        var transferring = Task.Run(() => fixture.Runtime.Transfer("game", remote.Object));
        try
        {
            await entered.Task.WaitAsync(TimeSpan.FromSeconds(10));
            var error = await Task.Run(() => Record.Exception(() => host.Send(RuntimeFixture.Message("game", 8))))
                .WaitAsync(TimeSpan.FromSeconds(5));
            Assert.IsType<ServerOverloadedException>(error);
        }
        finally { release.Set(); }

        await transferring.WaitAsync(TimeSpan.FromSeconds(10));
        host.Send(RuntimeFixture.Message("game", 9));
        remote.Verify(value => value.Send(It.Is<IMessage>(message => message.Args.GetInt32() == 9)), Times.Once);
        Assert.Equal(MovedHostPhase.Instance, host.State);
    }

    [Fact]
    public async Task Invalid_Transfer_Requests_Leave_Server_Usable()
    {
        await using var source = new RuntimeFixture();
        await using var target = new RuntimeFixture();
        GameTransferTests.Configure(source);
        GameTransferTests.Configure(target);
        await Assert.ThrowsAsync<ArgumentException>(() => source.Runtime.Transfer("game", source.Runtime));
        await Assert.ThrowsAsync<ArgumentNullException>(() => source.Runtime.Transfer("game", null!));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => source.Runtime.Transfer("missing", target.Runtime));
        var host = source.Runtime.Start("game");
        await source.Resolve<Task>("Games.Transfer", "game", target.Runtime);
        await Assert.ThrowsAsync<InvalidOperationException>(() => source.Runtime.Transfer("game", target.Runtime));
        host.Send(RuntimeFixture.Message("game", 8));
        await ((ManagedGameHost)target.Runtime.Find("game")).Enqueue(() => { });
        Assert.Equal(8, Assert.Single(target.Seen).Value);
        Assert.Equal(MovedHostPhase.Instance, host.State);
    }

    [Fact]
    public async Task Stopped_Target_Rejects_Arrival_Before_Publishing_It()
    {
        await using var target = new RuntimeFixture();
        GameTransferTests.Configure(target);
        await target.Runtime.Server.SoftStop();
        await Assert.ThrowsAsync<InvalidOperationException>(() => target.Runtime.Receive(EmptyGame));
        Assert.Empty(target.Runtime.Games);
    }

    [Fact]
    public async Task Transfer_Registration_Rejects_Invalid_Destinations_And_Capacity()
    {
        await using var fixture = new RuntimeFixture();
        GameTransferTests.Configure(fixture);
        Assert.Same(fixture.Runtime, fixture.Resolve<IRemoteServer>("Server.Remote"));
        Assert.Throws<ArgumentException>(() => fixture.Resolve<object>("Games.Transfer", 1, fixture.Runtime));
        Assert.Throws<ArgumentException>(() => fixture.Resolve<object>("Games.Transfer", "game", 1));
        Assert.Throws<ArgumentException>(() => fixture.Resolve<object>("Games.Transfer", "game", null!));
        using var scope = fixture.Scope.Enter();
        Assert.Throws<ArgumentOutOfRangeException>(() => new RegisterIoCDependencyGameTransfer(0).Execute());
    }
}
