using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class SnapshotRestoreRecoveryTests
{
    [Theory]
    [InlineData(false, false)]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public async Task Failed_Batch_Cleans_Up_Activated_Games_And_Can_Be_Retried(bool failCleanup, bool cancelCleanup)
    {
        using var gate = new SemaphoreSlim(1);
        var registry = new ManagedGameRegistry(new());
        var available = new Mock<IServer>();
        available.SetupGet(server => server.IsRunning).Returns(true);
        var attempts = 0;
        var hooks = new Mock<IGameActivation>();
        var cleanup = hooks.As<IGameSuspensionCleanup>();
        cleanup.SetupGet(x => x.SuspensionCleanup).Returns(cancelCleanup
            ? Task.FromCanceled(new CancellationToken(true)) : failCleanup
            ? Task.FromException(new IOException("cleanup failed")) : Task.CompletedTask);
        var life = new GameLifecycle(available.Object, registry, gate, _ => throw new NotSupportedException(), (game, _) =>
        {
            var h = new Mock<IManagedGameHost>();
            h.SetupGet(x => x.Activation).Returns(hooks.Object);
            h.Setup(x => x.Execute(It.IsAny<Action>())).Returns((Action action) =>
            {
                action();
                return Task.CompletedTask;
            });
            h.Setup(x => x.Wake()).Returns(() => ++attempts == 2 ? Task.FromException(new IOException()) : Task.CompletedTask);
            return h.Object;
        });
        var service = new GameSnapshotService(available.Object, registry, gate, id => Mock.Of<IManagedGame>(x => x.Id == id), life);
        var store = new MemorySnapshotStore(new());
        store.Save("one", "one");
        store.Save("two", "two");
        if (failCleanup || cancelCleanup)
        {
            var failure = await Assert.ThrowsAsync<AggregateException>(() => service.Restore(store));
            Assert.Equal(2, failure.Flatten().InnerExceptions.Count);
            if (cancelCleanup) Assert.Contains(failure.InnerExceptions, e => e is OperationCanceledException);
            else Assert.Contains("cleanup failed", failure.ToString());
        }
        else await Assert.ThrowsAsync<IOException>(() => service.Restore(store));
        hooks.Verify(x => x.Suspend(), Times.Once);
        var left = registry.Games.Count;
        var retry = await Record.ExceptionAsync(() => service.Restore(store));
        Assert.Equal((0, 2, true), (left, registry.Games.Count, retry == null));
    }
}
