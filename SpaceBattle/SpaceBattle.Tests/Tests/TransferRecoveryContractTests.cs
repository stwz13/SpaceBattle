using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class TransferRecoveryContractTests
{
    [Fact]
    public async Task Late_Cancellation_Cannot_Reactivate_The_Source()
    {
        await using var a = new RuntimeFixture();
        await using var b = new RuntimeFixture();
        GameTransferTests.Configure(a);
        GameTransferTests.Configure(b);
        var h = a.Runtime.Start("game");
        await a.Runtime.Transfer("game", b.Runtime).WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(MovedHostPhase.Instance, h.State);
        var target = Assert.IsAssignableFrom<IManagedGameHost>(b.Runtime.Find("game"));
        var error = await Record.ExceptionAsync(() => h.CancelTransfer().WaitAsync(TimeSpan.FromSeconds(10)));
        Assert.IsType<InvalidOperationException>(error);
        h.Send(RuntimeFixture.Message("game", 1));
        target.Send(RuntimeFixture.Message("game", 2));
        await target.Enqueue(() => { }).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal((MovedHostPhase.Instance, RunningHostPhase.Instance, 0, 2), (h.State, target.State, a.Seen.Count, b.Seen.Count));
    }

    [Fact]
    public async Task Cancellation_Protects_Buffer_Until_Recovery_Succeeds()
    {
        var gate = new object();
        var life = new GameHostLifecycle(gate);
        var wake = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var transfer = new GameHostTransferService(life, gate, () => { life.BeginMove(); return Task.FromResult("snap"); }, _ => wake.Task);
        await transfer.Begin([], 3);
        Assert.True(transfer.TrySend(Mock.Of<IMessage>()));
        var pending = transfer.Cancel();
        Assert.Throws<InvalidOperationException>(() => { _ = transfer.Cancel(); });
        var during = life.State;
        wake.SetException(new IOException());
        await Assert.ThrowsAsync<IOException>(() => pending);
        Assert.Equal((MovingHostPhase.Instance, MovingHostPhase.Instance, 1), (during, life.State, transfer.Buffered.Count));
        Assert.Throws<InvalidOperationException>(() => transfer.Commit(Mock.Of<IGameArrival>(), Mock.Of<IRemoteServer>()));
        Assert.Throws<InvalidOperationException>(transfer.CompleteRelocation);
    }

    [Fact]
    public async Task Retry_After_Activation_Failure_Processes_Buffer_Exactly_Once()
    {
        var calls = 0;
        var hooks = new Mock<IGameActivation>();
        hooks.Setup(x => x.Activate()).Callback(() => { if (++calls == 2) throw new IOException("wake failed"); });
        await using var source = new RuntimeFixture(1, activation: _ => hooks.Object);
        GameTransferTests.Configure(source);
        var host = source.Runtime.Start("game");
        var peer = new Mock<IRemoteServer>();
        peer.Setup(x => x.Receive(It.IsAny<string>())).Returns(() =>
        {
            host.Send(RuntimeFixture.Message("game", 7));
            return Task.FromException<IGameArrival>(new IOException("peer failed"));
        });
        var ex = await Assert.ThrowsAsync<AggregateException>(() => source.Runtime.Transfer("game", peer.Object).WaitAsync(TimeSpan.FromSeconds(8)));
        Assert.Equal(2, calls);
        Assert.Contains("wake failed", ex.ToString());
        Assert.Equal(MovingHostPhase.Instance, host.State);
        Assert.True(host.Game.Paused);
        Assert.Throws<ServerOverloadedException>(() => host.Send(RuntimeFixture.Message("game", 8)));
        await host.CancelTransfer().WaitAsync(TimeSpan.FromSeconds(5));
        await host.Enqueue(() => { }).WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(RunningHostPhase.Instance, host.State);
        Assert.False(host.Game.Paused);
        Assert.Equal(7, Assert.Single(source.Seen).Value);
    }
}
