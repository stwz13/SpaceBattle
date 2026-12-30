using Moq;
using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class ServerStartupRecoveryTests
{
    private static Server Create(ConsistentHashRing<IServerThread> ring, Func<IServerThread> factory, int count) =>
        new(ring, factory, _ => new CallbackCommand(() => { }), _ => new CallbackCommand(() => { }), count);

    [Fact]
    public void Factory_Failure_Closes_The_Server()
    {
        var server = Create(new(new Sha256HashFunction(), 32), () => throw new IOException(), 1);
        Assert.Throws<IOException>(server.Start);
        Assert.False(server.IsRunning);
        Assert.Throws<InvalidOperationException>(() => server.AddThread());
        Assert.Throws<InvalidOperationException>(server.Start);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Failed_Worker_Does_Not_Leave_Orphan_Routes(bool initial)
    {
        var ring = new ConsistentHashRing<IServerThread>(new Sha256HashFunction(), 32);
        var first = new Mock<IServerThread>();
        var completion = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        first.Setup(t => t.Start()).Returns(completion.Task);
        first.Setup(t => t.HardStop()).Callback(() => completion.TrySetResult());
        var second = new Mock<IServerThread>();
        second.Setup(t => t.Start()).Throws(new IOException());
        var n = 0;
        var server = Create(ring, () => ++n == 1 ? first.Object : second.Object, initial ? 2 : 1);
        try
        {
            if (initial) Assert.Throws<IOException>(server.Start);
            else { server.Start(); Assert.Throws<IOException>(() => server.AddThread()); }
            first.Verify(t => t.Start(), Times.Once);
            Assert.Equal(initial ? (false, 0, 0, true) : (true, 1, 1, false), (server.IsRunning, server.ThreadCount, ring.Count, completion.Task.IsCompleted));
        }
        finally { completion.TrySetResult(); }
    }

    [Fact]
    public async Task Stopped_Worker_Does_Not_Count_As_A_Removal_Alternative()
    {
        await using var f = new RuntimeFixture(2);
        var server = Assert.IsAssignableFrom<IServer>(f.Runtime.Server);
        var threads = server.Threads;
        var old = threads.First();
        var live = threads.Last();
        old.Thread.Add(new CallbackCommand(() => server.StopThread(old.Thread)));
        await old.Completion!.WaitAsync(TimeSpan.FromSeconds(5));
        var error = await Record.ExceptionAsync(() => server.RemoveThread(live.Id, _ => Task.CompletedTask).WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal((true, false), (error is InvalidOperationException, live.Completion!.IsCompleted));
    }

    [Fact]
    public void Startup_Preserves_Both_Failure_And_Cleanup_Error()
    {
        var worker = new Mock<IServerThread>();
        worker.Setup(x => x.Start()).Returns(Task.CompletedTask);
        worker.Setup(x => x.HardStop()).Throws(new IOException("cleanup"));
        var server = Create(new(new Sha256HashFunction(), 32), () => worker.Object, 1);
        var failure = Assert.Throws<AggregateException>(server.Start);
        Assert.Collection(failure.InnerExceptions, x => Assert.IsType<InvalidOperationException>(x),
            x => Assert.Equal("cleanup", x.Message));
        Assert.False(server.IsRunning);
        Assert.Empty(server.Threads);
    }

    [Fact]
    public void Legacy_Topology_Uses_Shutdown_And_Reports_Cleanup_Failure()
    {
        var topology = new Mock<IServerThreadTopology> { CallBase = true };
        var worker = new Mock<IServerThread>();
        topology.Setup(x => x.Spawn()).Throws(new IOException("factory"));
        topology.Setup(x => x.Shutdown(It.IsAny<Action<IServerThread>>()))
            .Returns((Action<IServerThread> stop) =>
            {
                stop(worker.Object);
                throw new IOException("cleanup");
            });
        var server = new Server(topology.Object, _ => Mock.Of<ICommand>(), _ => Mock.Of<ICommand>(),
            Mock.Of<IServerThreadRemovalExecutor>(), 1);
        var failure = Assert.Throws<AggregateException>(server.Start);
        Assert.Equal(new[] { "factory", "cleanup" }, failure.InnerExceptions.Select(e => e.Message));
        worker.Verify(x => x.HardStop(), Times.Once);
    }
}
