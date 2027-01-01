using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class GameTransferRecoveryTests
{
    [Fact]
    public async Task Stopping_after_receipt_prevents_activation_and_releases_the_gate()
    {
        using var gate = new SemaphoreSlim(1, 1);
        var server = new Mock<IServerAvailability>();
        server.SetupGet(s => s.IsRunning).Returns(true);
        var registry = new Mock<IManagedGameRegistry>(MockBehavior.Strict);
        registry.Setup(r => r.Contains("demo")).Returns(false);
        var game = Mock.Of<IManagedGame>(g => g.Id == "demo");
        var transfer = new GameTransferService(server.Object, registry.Object, gate,
            _ => game, (_, _) => throw new IOException("Unexpected host creation."),
            () => [], (commit, abort) => new GameArrival(new object(), commit, abort),
            10, () => Mock.Of<IRemoteServer>());

        var arrival = await transfer.Receive("snapshot");
        server.SetupGet(s => s.IsRunning).Returns(false);

        var error = Assert.Throws<InvalidOperationException>(() => arrival.Commit([]));
        Assert.Contains("not running", error.Message);
        Assert.False(arrival.IsCommitted);
        Assert.Equal(1, gate.CurrentCount);
        arrival.Abort();
    }

    [Fact]
    public async Task A_Committed_Arrival_Is_Published_At_The_Source_After_A_Commit_Error()
    {
        var failure = new IOException("local publication failed");
        var arrival = Mock.Of<IGameArrival>(value => value.IsCommitted);
        var remote = new Mock<IRemoteServer>(MockBehavior.Strict);
        remote.Setup(value => value.Receive("snapshot")).ReturnsAsync(arrival);
        var source = Source();
        source.SetupSequence(value => value.CommitTransfer(arrival, remote.Object)).Throws(failure).Pass();
        using var gate = new SemaphoreSlim(1);
        var transfer = Transfer(source.Object, gate);

        Assert.Same(failure, await Assert.ThrowsAsync<IOException>(() => transfer.Transfer("demo", remote.Object)));

        source.Verify(value => value.CommitTransfer(arrival, remote.Object), Times.Exactly(2));
        Assert.Equal(1, gate.CurrentCount);
    }

    [Fact]
    public async Task Abort_Failure_Preserves_Both_Errors_And_Still_Resumes_The_Source()
    {
        var failure = new IOException("commit failed");
        var abortFailure = new InvalidOperationException("abort failed");
        var arrival = new Mock<IGameArrival>();
        arrival.Setup(value => value.Abort()).Throws(abortFailure);
        var remote = new Mock<IRemoteServer>(MockBehavior.Strict);
        remote.Setup(value => value.Receive("snapshot")).ReturnsAsync(arrival.Object);
        var source = Source();
        source.Setup(value => value.CommitTransfer(arrival.Object, remote.Object)).Throws(failure);
        source.SetupGet(value => value.State).Returns(MovingHostPhase.Instance);
        source.Setup(value => value.CancelTransfer()).Returns(Task.CompletedTask);
        using var gate = new SemaphoreSlim(1);
        var transfer = Transfer(source.Object, gate);

        var error = await Assert.ThrowsAsync<AggregateException>(() => transfer.Transfer("demo", remote.Object));

        Assert.Collection(error.InnerExceptions, first => Assert.Same(failure, first), second => Assert.Same(abortFailure, second));
        source.Verify(value => value.CancelTransfer(), Times.Once());
        Assert.Equal(1, gate.CurrentCount);
    }

    private static Mock<IManagedGameHost> Source()
    {
        var source = new Mock<IManagedGameHost>(MockBehavior.Strict);
        source.Setup(value => value.BeginTransfer(It.IsAny<List<IMessage>>(), 10)).ReturnsAsync("snapshot");
        return source;
    }

    private static GameTransferService Transfer(IManagedGameHost source, SemaphoreSlim gate)
    {
        var catalog = new Mock<IManagedGameRegistry>(MockBehavior.Strict);
        catalog.Setup(value => value.FindManaged("demo")).Returns(source);
        return new GameTransferService(Mock.Of<IServerAvailability>(), catalog.Object, gate,
            _ => throw new InvalidOperationException(), (_, _) => throw new InvalidOperationException(),
            () => [], (_, _) => throw new InvalidOperationException(), 10, () => Mock.Of<IRemoteServer>());
    }
}
