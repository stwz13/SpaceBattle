using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class RuntimeRecoveryCoverageTests
{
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
            Assert.Equal(GameHostState.Moving, lifecycle.State);
        }
        finally { release.SetResult(); }
        await confirmation.WaitAsync(TimeSpan.FromSeconds(10));

        Assert.Equal(GameHostState.Running, lifecycle.State);
        Assert.Empty(transfer.Buffered);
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
        Assert.Equal(GameHostState.Moving, host.State);

        activation.Setup(value => value.Activate());
        await host.Resume();
        Assert.False(host.Game.Paused);
        Assert.Equal(GameHostState.Running, host.State);
        activation.Verify(value => value.Suspend(), Times.Once());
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
        Assert.Equal(GameHostState.Moving, lifecycle.State);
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
