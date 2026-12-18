using Platform.Contracts;
using Platform.Runtime;
using SpaceBattle.Lib;

namespace Platform.Tests;

public sealed class SerialInstanceTests
{
    private sealed class Counter : IHandler<string, int>
    {
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private int _count;
        public async ValueTask<Outcome<int>> Execute(CallContext context, string command)
        {
            if (command == "wait") await Release.Task.WaitAsync(TimeSpan.FromSeconds(10));
            if (command == "fail") throw new InvalidOperationException();
            return new Outcome<int>.Success(++_count, _count);
        }
    }

    private sealed class Module : IApplicationModule
    {
        public string Id => "count";
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration registration) =>
            registration.Provide<IHandler<string, int>, Counter>(Lifetime.Process);
    }

    [Fact]
    public async Task Independent_instances_run_concurrently_and_drain_in_order()
    {
        var profile = new ProfileBuilder().Add(new Module()).Build();
        using var root = profile.Start();
        using var other = profile.Start();
        await using var a = new SerialInstance<string, int>(root, "count", "a", new QueueScheduler(), 2);
        await using var b = new SerialInstance<string, int>(other, "count", "b", new QueueScheduler(), 2);
        static CallContext Call(string id) => new("count", id, Guid.NewGuid(), "test");
        var first = a.Execute(Call("a"), "wait").AsTask();
        var second = a.Execute(Call("a"), "next").AsTask();
        Assert.Equal(new Outcome<int>.Rejected(Failure.Overloaded), await a.Execute(Call("a"), "full"));
        Assert.Equal(new Outcome<int>.Rejected(Failure.InvalidInput), await b.Execute(Call("a"), "wrong"));
        await Assert.ThrowsAsync<InvalidOperationException>(() => b.Execute(Call("b"), "fail").AsTask());
        Assert.Equal(new Outcome<int>.Success(1, 1), await b.Execute(Call("b"), "next"));
        var canceled = new CallContext("count", "b", Guid.NewGuid(), "s", cancellation: new CancellationToken(true));
        Assert.Equal(new Outcome<int>.Rejected(Failure.Canceled), await b.Execute(canceled, "next"));
        var stop = a.DisposeAsync().AsTask();
        Assert.False(second.IsCompleted);
        Assert.False(stop.IsCompleted);
        Assert.IsType<Counter>(root.Get<IHandler<string, int>>()).Release.SetResult();
        await stop.WaitAsync(TimeSpan.FromSeconds(10));
        Assert.Equal(new Outcome<int>.Success(1, 1), await first);
        Assert.Equal(new Outcome<int>.Success(2, 2), await second);
        Assert.Equal(new Outcome<int>.Rejected(Failure.Overloaded), await a.Execute(Call("a"), "late"));
    }
}
