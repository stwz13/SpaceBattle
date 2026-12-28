using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class ExtensibleServerHostTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Substituted_Thread_Components_Preserve_Evacuation_Rollback_And_Shutdown(bool priorityQueues)
    {
        IConsistentHashRing<IServerThread>? routing = null;
        var topologies = new Mock<IServerThreadTopologyFactory>();
        topologies.Setup(factory => factory.Create(It.IsAny<IConsistentHashRing<IServerThread>>(), It.IsAny<Func<IServerThread>>()))
            .Returns((IConsistentHashRing<IServerThread> ring, Func<IServerThread> create) =>
            {
                routing = ring;
                return new ServerThreadTopology(ring, create, "Worker");
            });
        var loops = new List<RecordingThreadLoop>();
        var loopFactory = new Mock<IServerThreadLoopFactory>();
        loopFactory.Setup(factory => factory.Create(It.IsAny<ICommandConsumer>(), It.IsAny<IScheduler>(), It.IsAny<ICommandReceiver>()))
            .Returns((ICommandConsumer inbox, IScheduler scheduler, ICommandReceiver executor) =>
            {
                var loop = new RecordingThreadLoop(new ServerThreadLoop(inbox, scheduler, executor));
                loops.Add(loop);
                return loop;
            });
        var standardRemoval = new ServerThreadRemovalService(thread => new CallbackCommand(thread.SoftStop));
        var removal = new Mock<IServerThreadRemovalExecutor>();
        removal.Setup(value => value.Remove(It.IsAny<IServerThreadMembership>(), It.IsAny<string>(), It.IsAny<Func<IServerThread, Task>>()))
            .Returns(standardRemoval.Remove);
        var extension = new ConfigureServerExtension(registration =>
        {
            registration.UseThreadTopologyFactory(topologies.Object);
            registration.UseThreadLoopFactory(loopFactory.Object);
            registration.UseThreadRemovalExecutor(removal.Object);
        });
        var app = JwtServerComposition.Create(new ServerOptions
        {
            ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings(),
            Threads = { ThreadCount = 2 },
            Queues = { PriorityQueues = priorityQueues },
            World = { Games = ["demo"] }
        }, new MemorySnapshotStore(new()), null, null, [extension]);

        await app.Start().WaitAsync(Timeout);
        var server = Assert.IsAssignableFrom<IServer>(app.Runtime.Server);
        var worker = server.Threads[0];
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var failure = new InvalidOperationException("Evacuation failed.");
        var pendingRemoval = server.RemoveThread(worker.Id, async removed =>
        {
            Assert.Same(worker.Thread, removed);
            entered.SetResult();
            await release.Task.WaitAsync(Timeout);
            throw failure;
        });
        try
        {
            try
            {
                await entered.Task.WaitAsync(Timeout);
                Assert.Equal("Worker-0", worker.Id);
                Assert.Equal(1, routing!.Count);
                Assert.Throws<InvalidOperationException>(server.AddThread);
                await Assert.ThrowsAsync<InvalidOperationException>(server.SoftStop);
            }
            finally { release.TrySetResult(); }

            Assert.Same(failure, await Assert.ThrowsAsync<InvalidOperationException>(() => pendingRemoval.WaitAsync(Timeout)));
            Assert.Equal(2, routing!.Count);
            Assert.Equal(2, server.ThreadCount);
            await app.Runtime.Rebalancing!.AddThread().WaitAsync(Timeout);
            Assert.Equal("Worker-2", server.Threads.Last().Id);
            await app.Runtime.ThreadRemoval!.RemoveThread(server.Threads[2].Id).WaitAsync(Timeout);
            Assert.Equal(2, routing.Count);
            Assert.Equal(2, server.ThreadCount);
            await Assert.Single(app.Runtime.Games).Enqueue(() => { }).WaitAsync(Timeout);
        }
        finally { await app.Stop().WaitAsync(Timeout); }

        topologies.Verify(factory => factory.Create(It.IsAny<IConsistentHashRing<IServerThread>>(), It.IsAny<Func<IServerThread>>()),
            Times.Once);
        Assert.All(loops, loop =>
        {
            Assert.True(loop.Steps > 0);
            Assert.Equal(1, loop.Drains);
        });
        Assert.Equal(0, routing!.Count);
        removal.Verify(value => value.Remove(It.IsAny<IServerThreadMembership>(), It.IsAny<string>(), It.IsAny<Func<IServerThread, Task>>()),
            Times.Exactly(2));
    }
}
