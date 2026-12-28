namespace Platform.Tests;

public sealed class WorkerIsolationTests
{
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Accepted_peer_work_survives_overflow_failure_and_repeated_shutdown(bool priority)
    {
        await using var workers = new WorkerSettings(1, 2, 8, priority).Create();
        var errors = new Errors();
        var other = new Errors();
        var a = workers.Attach(errors);
        var b = workers.Attach(other);
        a.Start();
        b.Start();
        var first = a.Find("a");
        var second = b.Find("b");
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var exception = new IOException();
        var broken = new SharedCallback(() => throw exception);
        var calls = new List<string>();
        first.Add(new SharedCallback(() =>
        {
            entered.SetResult();
            release.Wait(Timeout);
        }));
        try
        {
            await entered.Task.WaitAsync(Timeout);
            Assert.True(first.TryAdd(broken));
            Assert.True(first.TryAdd(new SharedCallback(() => calls.Add("backlog"))));
            Assert.False(first.TryAdd(broken));
            Assert.True(second.TryAdd(new SharedCallback(() => calls.Add("accepted"))));
            Assert.False(first.TryAdd(broken));
        }
        finally { release.Set(); }
        await Task.WhenAll(a.SoftStop(), a.SoftStop()).WaitAsync(Timeout);
        var failure = Assert.Single(errors.Failures);
        Assert.Same(broken, failure.Command);
        Assert.Same(exception, failure.Error);
        Assert.False(first.TryAdd(broken));
        second.Add(new SharedCallback(() => calls.Add("after")));
        await b.SoftStop().WaitAsync(Timeout);
        Assert.Equal(["accepted", "backlog", "after"], calls);
        Assert.Empty(other.Failures);
        Assert.Equal(42, await workers.Workers.Run("probe", () => 42, default).WaitAsync(Timeout));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Distinct_applications_have_separate_limits_even_when_routing_keys_match(bool priority)
    {
        await using var host = new WorkerSettings(1, 2, 8, priority).Create();
        var a = new WorkerAccess(host).Workers;
        var b = new WorkerAccess(host).Workers;
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        using var release = new ManualResetEventSlim();
        var blocker = a.Run("key", () =>
        {
            entered.SetResult();
            return release.Wait(Timeout);
        }, default);
        var events = new List<string>();
        Task<int> Send(Platform.Contracts.IWorkPool pool, string label) => pool.Run("key", () =>
        {
            events.Add(label);
            return events.Count;
        }, default);
        await entered.Task.WaitAsync(Timeout);
        Task<int>[] accepted;
        try
        {
            accepted = [Send(a, "a1"), Send(a, "a2"), Send(b, "b1"), Send(b, "b2")];
            await Assert.ThrowsAsync<Platform.Contracts.Rejection>(() => Send(a, "overflow"));
        }
        finally { release.Set(); }
        Assert.True(await blocker.WaitAsync(Timeout));
        await Task.WhenAll(accepted).WaitAsync(Timeout);
        Assert.Equal(["a1", "b1", "a2", "b2"], events);
        Assert.Equal(5, await Send(a, "recovered").WaitAsync(Timeout));
    }

    private sealed class Errors : IExceptionHandler
    {
        public List<(ICommand Command, Exception Error)> Failures { get; } = [];
        public void Handle(ICommand command, Exception exception) => Failures.Add((command, exception));
    }
}
