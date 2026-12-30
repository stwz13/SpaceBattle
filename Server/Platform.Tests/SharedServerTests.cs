using Platform.Contracts;
using Adapters.Execution;

namespace Platform.Tests;

public sealed class SharedServerTests : IExceptionHandler, ICommand
{
    private readonly TaskCompletionSource<Exception> _error = new(TaskCreationOptions.RunContinuationsAsynchronously);
    void IExceptionHandler.Handle(ICommand command, Exception exception) => _error.SetResult(exception);
    void ICommand.Execute() => throw new IOException();

    [Fact]
    public async Task Stopped_host_rejects_new_bindings()
    {
        var host = new WorkerHost(1, 16, 64);
        await host.DisposeAsync();
        Assert.Throws<InvalidOperationException>(() => host.Attach(this));
    }

    [Fact]
    public async Task Only_the_operator_can_expand_the_pool_and_live_sessions_see_stable_targets()
    {
        await using var resources = new ResourceGroup();
        var owner = resources.Own(new WorkerHost(1, 16, 64));
        IWorkerHost access = new WorkerAccess(owner);
        Assert.False(access is IWorkerCapacity);
        Assert.False(access is IAsyncDisposable);
        var binding = access.Attach(this);
        binding.Start();
        var original = binding.Find("first");
        binding.RegisterPlacement(() => new TestPlacement());
        Assert.Throws<InvalidOperationException>(() => binding.RegisterPlacement(() => new TestPlacement()));
        var host = new SharedComposition(resources, ".", "operator", access);
        var (_, console) = await host.Start(null, [], new WorkerControlModule(owner));
        var (_, child) = await host.Start(null, []);
        var request = Wire.Write(new SharedRequest("server", "add-worker"));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => child.Execute(request));
        Assert.Equal(1, binding.ThreadCount);
        Assert.Equal(Wire.Write(new { Threads = 2 }), await console.Execute(request));
        Assert.Equal(2, binding.ThreadCount);
        Assert.Equal(Wire.Write(new { Rebalanced = true }), await console.Execute(
            Wire.Write(new SharedRequest("server", "rebalance"))));
        Assert.Same(original, binding.Targets[0].Thread);
        var added = binding.Targets[1].Thread;
        var key = Enumerable.Range(0, 4096).Select(i => $"key-{i}").First(key => binding.Find(key) == added);
        Assert.Equal(added.ThreadId, await access.Workers.Run(key, () => Environment.CurrentManagedThreadId, default));
        Assert.NotEqual(original.ThreadId, added.ThreadId);
        var removal = Wire.Write(new SharedRequest(binding.Targets[1].Id, "remove-worker"));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => child.Execute(removal));
        Assert.Equal(Wire.Write(new { Threads = 1 }), await console.Execute(removal));
        Assert.Same(original, binding.Find(key));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => owner.RemoveWorker("missing"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => owner.RemoveWorker(binding.Targets[0].Id));
        Assert.Single(binding.Targets);
        await binding.SoftStop();
    }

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
        var first = host.Attach(this);
        var second = host.Attach(other);
        Assert.False(first.IsRunning);
        first.Start();
        second.Start();
        Assert.Throws<InvalidOperationException>(first.Start);
        var a = first.Find("one");
        var b = second.Find("two");
        Assert.Same(a, Assert.Single(first.Targets).Thread);
        Assert.Equal(1, first.ThreadCount);
        Assert.True(first.IsRunning);
        Assert.False(a.IsStopping);
        Assert.False(a is IServerThread);
        Assert.True(a.TryAdd(this));
        Assert.IsType<IOException>(await _error.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.False(other._error.Task.IsCompleted);
        Assert.Equal(a.ThreadId, b.ThreadId);
        Assert.Equal(a.ThreadId, await host.Workers.Run("key", () => Environment.CurrentManagedThreadId, default));
        Assert.NotSame(a, b);
        await first.HardStop().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(a.IsStopping);
        Assert.Throws<InvalidOperationException>(() => a.Add(this));
        Assert.True(second.IsRunning);
        b.Schedule(other);
        Assert.IsType<IOException>(await other._error.Task.WaitAsync(TimeSpan.FromSeconds(5)));
        await second.SoftStop().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(42, await host.Workers.Run("test", () => 42, default));
    }

    [Fact]
    public async Task Failed_handler_faults_only_the_affected_application()
    {
        await using var host = new WorkerHost(1, 8, 4);
        var app = host.Attach(this);
        app.Start();
        var target = app.Find("a");
        target.Add(this);
        target.Add(this);
        await Assert.ThrowsAsync<InvalidOperationException>(() => app.SoftStop().WaitAsync(TimeSpan.FromSeconds(5)));
        Assert.False(target.TryAdd(this));
        Assert.Equal(1, await host.Workers.Run("test", () => 1, default));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Shutdown_tracks_accepted_commands_and_their_continuations(bool hard)
    {
        await using var host = new WorkerHost(1, 1, 4);
        var app = host.Attach(this);
        app.Start();
        var target = app.Find("game");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var count = 0;
        var next = new SharedCallback(() => count++);
        target.Add(new SharedCallback(() =>
        {
            entered.SetResult();
            release.Wait(TimeSpan.FromSeconds(5));
            target.Schedule(next);
        }));
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(target.TryAdd(next));
        Assert.False(target.TryAdd(next));
        var stopped = hard ? app.HardStop() : app.SoftStop();
        Assert.False(stopped.IsCompleted);
        Assert.False(target.TryAdd(next));
        release.Set();
        await stopped.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(hard ? 0 : 2, count);
        await app.SoftStop();
    }

    [Fact]
    public async Task Disabling_a_target_suppresses_only_its_own_work()
    {
        await using var host = new WorkerHost(1, 8, 4);
        var app = host.Attach(this);
        app.Start();
        var target = app.Find("one");
        target.Add(new SharedCallback(() =>
        {
            target.Add(this);
            app.StopTarget(target);
        }));
        await host.Workers.Run("one", () => 1, default);
        await app.SoftStop().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.True(target.IsStopping);
        Assert.False(target.TryAdd(this));
        Assert.False(_error.Task.IsCompleted);
    }
}
