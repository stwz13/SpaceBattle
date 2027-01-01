using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class BattleCompletionCoverageTests
{
    [Theory]
    [InlineData("removed")]
    [InlineData("stopped")]
    [InlineData("replaced")]
    public async Task A_Delayed_Completion_Cannot_Archive_An_Inactive_Or_Replaced_Game(string change)
    {
        var original = Mock.Of<IManagedGame>(game => game.Id == "demo");
        var scheduledHost = Mock.Of<IManagedGameHost>(host => host.Game == original);
        var remaining = new Mock<IManagedGameHost>(MockBehavior.Strict);
        remaining.SetupGet(host => host.Id).Returns("demo");
        remaining.SetupGet(host => host.State).Returns(change == "stopped" ? StoppedHostPhase.Instance : RunningHostPhase.Instance);
        remaining.SetupGet(host => host.Game).Returns(Mock.Of<IManagedGame>(game => game.Id == "demo"));
        var inspected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var registry = new Mock<IManagedGameRegistry>(MockBehavior.Strict);
        registry.SetupGet(value => value.Games).Returns(() =>
        {
            inspected.SetResult();
            return change == "removed" ? [] : [remaining.Object];
        });
        var store = new Mock<IBattleResultStore>(MockBehavior.Strict);
        var log = new Mock<ILog>(MockBehavior.Strict);
        using var gate = new SemaphoreSlim(1);
        var completion = Create(store.Object, registry.Object, gate, log.Object);

        completion(scheduledHost, new BattleOutcome(true, true, "p"));
        await inspected.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(await gate.WaitAsync(TimeSpan.FromSeconds(10)));
        gate.Release();

        store.VerifyNoOtherCalls();
        log.VerifyNoOtherCalls();
        registry.Verify(value => value.Remove("demo"), Times.Never());
        remaining.Verify(value => value.MarkStopped(), Times.Never());
    }

    [Fact]
    public async Task An_Active_Game_Is_Archived_Without_A_Lobby_Release_Callback()
    {
        var game = new Mock<IManagedGame>();
        game.SetupGet(value => value.Id).Returns("demo");
        game.SetupProperty(value => value.Paused);
        var host = new Mock<IManagedGameHost>();
        host.SetupGet(value => value.Id).Returns("demo");
        host.SetupGet(value => value.State).Returns(RunningHostPhase.Instance);
        host.SetupGet(value => value.Game).Returns(game.Object);
        var removed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var registry = new Mock<IManagedGameRegistry>(MockBehavior.Strict);
        registry.SetupGet(value => value.Games).Returns([host.Object]);
        registry.Setup(value => value.Remove("demo")).Callback(() => removed.SetResult()).Returns(true);
        var outcome = new BattleOutcome(true, true, "p");
        var store = new Mock<IBattleResultStore>(MockBehavior.Strict);
        store.Setup(value => value.Save("demo", outcome));
        var log = new Mock<ILog>(MockBehavior.Strict);
        using var gate = new SemaphoreSlim(1);
        var completion = Create(store.Object, registry.Object, gate, log.Object);

        completion(host.Object, outcome);
        await removed.Task.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.True(await gate.WaitAsync(TimeSpan.FromSeconds(10)));
        gate.Release();

        Assert.True(game.Object.Paused);
        host.Verify(value => value.MarkStopped(), Times.Once());
        store.VerifyAll();
        log.VerifyNoOtherCalls();
    }

    private static Action<IManagedGameHost, BattleOutcome> Create(IBattleResultStore store, IManagedGameRegistry registry,
        SemaphoreSlim gate, ILog log)
    {
        var completion = ExtensionDependencyBranchTests.CreateLib(typeof(RegisterIoCDependencyBattleCompletion).Assembly, "BattleCompletion", [store, registry, gate, log, null]);
        return completion.GetType().GetMethod("Schedule")!.CreateDelegate<Action<IManagedGameHost, BattleOutcome>>(completion);
    }
}
