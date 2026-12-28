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
        Assert.Equal(["accepted", "after"], calls);
        Assert.Empty(other.Failures);
        Assert.Equal(42, await workers.Workers.Run("probe", () => 42, default).WaitAsync(Timeout));
    }

    private sealed class Errors : IExceptionHandler
    {
        public List<(ICommand Command, Exception Error)> Failures { get; } = [];
        public void Handle(ICommand command, Exception exception) => Failures.Add((command, exception));
    }
}
