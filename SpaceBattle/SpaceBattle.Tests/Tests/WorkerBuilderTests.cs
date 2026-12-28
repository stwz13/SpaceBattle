using Moq;

namespace SpaceBattle.Tests;

public sealed class WorkerBuilderTests
{
    [Fact]
    public void External_worker_pool_keeps_its_own_admission_policy()
    {
        var pool = Mock.Of<Platform.Contracts.IWorkPool>();
        var host = Mock.Of<IWorkerHost>(worker => worker.Workers == pool);
        Assert.Same(pool, new WorkerAccess(host).Workers);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Host_uses_supplied_components_and_preserves_worker_execution(bool priority)
    {
        var factories = new WorkerFactories();
        var topology = new Mock<IServerThreadTopologyFactory>();
        topology.Setup(t => t.Create(It.IsAny<IConsistentHashRing<IServerThread>>(), It.IsAny<Func<IServerThread>>()))
            .Returns((IConsistentHashRing<IServerThread> routes, Func<IServerThread> create) =>
                new ServerThreadTopology(routes, create));
        var loops = new Mock<IServerThreadLoopFactory>();
        loops.Setup(t => t.Create(It.IsAny<ICommandConsumer>(), It.IsAny<IScheduler>(), It.IsAny<ICommandReceiver>()))
            .Returns((ICommandConsumer queue, IScheduler scheduler, ICommandReceiver receiver) =>
                new ServerThreadLoop(queue, scheduler, receiver));
        factories.UseThreadTopologyFactory(topology.Object);
        factories.UseThreadLoopFactory(loops.Object);
        factories.UseThreadRemovalExecutor(Mock.Of<IServerThreadRemovalExecutor>());
        factories.UseThreadSchedulerFactory(() => new QueueScheduler());
        if (!priority) factories.UseThreadInboxFactory(size => new BlockingCommandQueue(size));
        var builder = new WorkerHostBuilder(1, 8, 16) { Factories = factories };
        await using var host = builder.WithPriority(priority).Build();
        var worker = await host.Workers.Run("probe", () => Environment.CurrentManagedThreadId, default);
        Assert.Equal(worker, await host.Workers.Run("probe", () => Environment.CurrentManagedThreadId, default));
        topology.VerifyAll();
        loops.VerifyAll();
    }
}
