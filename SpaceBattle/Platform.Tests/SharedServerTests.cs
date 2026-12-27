using Platform.Contracts;
using Adapters.Execution;

namespace Platform.Tests;

public sealed class SharedServerTests : IExceptionHandler, ICommand
{
    private readonly TaskCompletionSource<Exception> _error = new(TaskCreationOptions.RunContinuationsAsynchronously);
    void IExceptionHandler.Handle(ICommand command, Exception exception) => _error.SetResult(exception);
    void ICommand.Execute() => throw new IOException();

    [Fact]
    public async Task Empty_host_owns_and_releases_its_workers_without_application_packages()
    {
        var lifetime = new ResourceGroup();
        var workers = lifetime.Own(new WorkerHost(2, 8, 8));
        try
        {
            var host = new SharedComposition(lifetime, ".", "operator", workers);
            var (session, console) = await host.Start(null, []);
            Assert.False(session.Stopping.IsCancellationRequested);
            var id = await workers.Workers.Run("key", () => Environment.CurrentManagedThreadId, default)
                .WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(id, await workers.Workers.Run("key", () => Environment.CurrentManagedThreadId, default));
            await Assert.ThrowsAsync<KeyNotFoundException>(() => console.Execute(
                Wire.Write(new SharedRequest("missing", "save", Path: "unused", Hosted: true))));
            await session.DisposeAsync();
        }
        finally { await lifetime.DisposeAsync(); }
        await Assert.ThrowsAsync<InvalidOperationException>(() => workers.Workers.Run("key", () => 1, default));
    }

    [Fact]
    public async Task Closing_the_application_does_not_stop_the_worker_pool()
    {
        await using var host = new WorkerHost(1, 8, 4);
        var other = new SharedServerTests();
        var first = host.Attach(this, new ConsistentHashRing<IServerThread>(new FnvHashFunction(), 4));
        var second = host.Attach(other, new ConsistentHashRing<IServerThread>(new FnvHashFunction(), 4));
        first.Start();
        second.Start();
        var a = Assert.Single(first.Threads).Thread;
        var b = Assert.Single(second.Threads).Thread;
        await Assert.ThrowsAsync<InvalidOperationException>(a.Start);
        Assert.True(a.TryAdd(this));
        Assert.IsType<IOException>(await _error.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.False(other._error.Task.IsCompleted);
        Assert.Equal(a.ThreadId, b.ThreadId);
        Assert.Equal(a.ThreadId, await host.Workers.Run("key", () => Environment.CurrentManagedThreadId, default));
        Assert.NotSame(a, b);
        await first.HardStop().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(a.IsStopping);
        second.EnsureRunning();
        b.Schedule(other);
        Assert.IsType<IOException>(await other._error.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        await second.SoftStop().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(42, await host.Workers.Run("test", () => 42, default));
    }

    [Fact]
    public async Task Failed_handler_faults_only_the_affected_lane()
    {
        await using var host = new WorkerHost(1, 1, 4);
        var app = host.Attach(this, new ConsistentHashRing<IServerThread>(new FnvHashFunction(), 4));
        var lane = app.AddThread();
        lane.Add(this);
        Assert.False(lane.TryAdd(this));
        lane.Interrupt(this);
        app.Start();
        var completion = app.Threads.First().Completion!;
        await Assert.ThrowsAsync<InvalidOperationException>(() => completion.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.Equal(1, await host.Workers.Run("test", () => 1, default));
        await Assert.ThrowsAsync<InvalidOperationException>(() => app.HardStop());
    }
}
