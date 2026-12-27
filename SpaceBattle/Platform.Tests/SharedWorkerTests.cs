using Platform.Contracts;
using Adapters.Execution;

namespace Platform.Tests;

public sealed class SharedWorkerTests
{
    [Fact]
    public async Task Shared_dispatch_waits_for_the_selected_worker_and_returns_the_original_reply()
    {
        var stub = new WorkerStub();
        var module = new SharedExecutionModule(stub.Pool, "scope");
        using var root = new ProfileBuilder().Add(module).Build().Start();
        var context = new CallContext("test", "instance", Guid.NewGuid(), "user");
        var reply = new Reply(Guid.NewGuid(), 7);
        var pending = new SharedDispatch(stub.Pool, "scope").Execute(context, () => reply);
        Assert.False(pending.IsCompleted);
        stub.Step();
        Assert.Same(reply, Assert.IsType<Outcome<Reply>.Success>(await pending).Value);
    }

    [Fact]
    public async Task Failed_and_cancelled_work_does_not_kill_the_worker()
    {
        var stub = new WorkerStub();
        var error = stub.Pool.Run<int>("a", () => throw new IOException(), default);
        stub.Step();
        await Assert.ThrowsAsync<IOException>(() => error);
        using var cancel = new CancellationTokenSource();
        var skipped = stub.Pool.Run<int>("b", () => throw new IOException(), cancel.Token);
        cancel.Cancel();
        stub.Step();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => skipped);
        var next = stub.Pool.Run("c", () => 3, default);
        stub.Step();
        Assert.Equal(3, await next);
    }

    [Fact]
    public async Task Refused_and_abandoned_work_never_waits_for_a_dead_worker()
    {
        var stub = new WorkerStub();
        var abandoned = stub.Pool.Run("a", () => 1, default);
        var refusal = await Assert.ThrowsAsync<Rejection>(() => stub.Pool.Run("b", () => 2, default));
        Assert.Equal(Failure.Overloaded, refusal.Reason);
        stub.Lifetime.SetResult();
        await Assert.ThrowsAsync<InvalidOperationException>(() => abandoned.WaitAsync(TimeSpan.FromSeconds(3)));
        await Assert.ThrowsAsync<InvalidOperationException>(() => stub.Pool.Run("c", () => 3, default));
        var stopped = new WorkerStub();
        stopped.Thread.HardStop();
        await Assert.ThrowsAsync<InvalidOperationException>(() => stopped.Pool.Run("c", () => 3, default));
        var ring = new ConsistentHashRing<IServerThread>(new FnvHashFunction(), 4);
        ring.Add("removed", stub.Thread);
        await Assert.ThrowsAsync<InvalidOperationException>(() =>
            new ServerWorkPool(ring, stopped).Run("x", () => 1, default));
        Assert.Throws<ArgumentNullException>(() => new ServerWorkPool(null!, stub));
        Assert.Throws<ArgumentNullException>(() => new ServerWorkPool(ring, null!));
    }
    [Fact]
    public async Task Distinct_instance_keys_execute_on_the_same_real_server_thread()
    {
        var stub = new WorkerStub();
        var worker = stub.Thread.Start();
        try
        {
            var caller = Environment.CurrentManagedThreadId;
            var first = await stub.Pool.Run("first", () => Environment.CurrentManagedThreadId, default)
                .WaitAsync(TimeSpan.FromSeconds(5));
            var second = await stub.Pool.Run("second", () => Environment.CurrentManagedThreadId, default)
                .WaitAsync(TimeSpan.FromSeconds(5));
            Assert.NotEqual(caller, first);
            Assert.Equal(stub.Thread.ThreadId, first);
            Assert.Equal(first, second);
        }
        finally
        {
            stub.Thread.HardStop();
            await worker.WaitAsync(TimeSpan.FromSeconds(5));
        }
    }
}
