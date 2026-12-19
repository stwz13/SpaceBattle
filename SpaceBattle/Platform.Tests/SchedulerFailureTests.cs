using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;
using SpaceBattle.Lib;

namespace Platform.Tests;

public sealed class SchedulerFailureTests
{
    private sealed class Broken(int failAt, bool failAdd) : IScheduler
    {
        private readonly QueueScheduler _queue = new();
        private int _calls;
        public bool HasCommand() => _queue.HasCommand();
        public void Add(ICommand command)
        {
            _queue.Add(command);
            if (failAdd && ++_calls == failAt) throw new IOException();
        }
        public ICommand Select()
        {
            var next = _queue.Select();
            if (!failAdd && ++_calls == failAt) throw new IOException();
            return next;
        }
    }

    private static CallContext Call() => new("execution", "one", Guid.NewGuid(), "tester");

    [Theory, InlineData(false), InlineData(true)]
    public async Task Initial_failure_closes_admission_and_drains(bool add)
    {
        await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Build().StartAsync();
        var api = new SerialInstance<Func<Reply>, Reply>(root, "execution", "one", new Broken(1, add), 4);
        Assert.Throws<IOException>(() => { _ = api.Execute(Call(), () => throw new InvalidOperationException()); });
        var next = api.Execute(Call(), () => throw new InvalidOperationException()).AsTask();
        await api.DisposeAsync().AsTask().WaitAsync(TimeSpan.FromSeconds(5));
        Assert.Equal(new Outcome<Reply>.Rejected(Failure.Overloaded), await next);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Failure_after_acceptance_settles_waiters_and_preserves_active_call(bool add)
    {
        await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Build().StartAsync();
        var api = new SerialInstance<Func<Reply>, Reply>(root, "execution", "one", new Broken(add ? 3 : 2, add), 4);
        using var release = new ManualResetEventSlim();
        var entered = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = api.Execute(Call(), () =>
        {
            entered.SetResult();
            Assert.True(release.Wait(TimeSpan.FromSeconds(10)));
            return new Reply(Guid.NewGuid(), 1);
        }).AsTask();
        await entered.Task.WaitAsync(TimeSpan.FromSeconds(5));
        var waiting = api.Execute(Call(), () => throw new InvalidOperationException()).AsTask();
        if (add) Assert.Throws<IOException>(() => { _ = api.Execute(Call(), () => throw new InvalidOperationException()); });
        var closing = api.DisposeAsync().AsTask();
        Assert.False(closing.IsCompleted);
        release.Set();
        await closing.WaitAsync(TimeSpan.FromSeconds(5));
        Assert.IsType<Outcome<Reply>.Success>(await first);
        await Assert.ThrowsAsync<IOException>(() => waiting.WaitAsync(TimeSpan.FromSeconds(5)));
    }
}
