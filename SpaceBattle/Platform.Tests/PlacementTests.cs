using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    [Fact]
    public async Task Placement_limits_concurrency_and_avoids_moving_back_for_minor_load_changes()
    {
        var placement = new Placement(1, 2);
        var high = new NodeLoad("source", 8, 1, 0);
        var low = new NodeLoad("target", 1, 0.1, 2);
        var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var first = placement.Rebalance(high, [high, low], node =>
        {
            Assert.Equal("target", node);
            return release.Task;
        });
        Assert.False(await placement.Rebalance(high, [low], _ => Task.CompletedTask));
        release.SetResult();
        Assert.True(await first);
        Assert.False(await placement.Rebalance(low, [high], _ => Task.CompletedTask));
    }

    private sealed class SlowModule : IApplicationModule, IApplication
    {
        public string Id => "slow";
        public int SdkVersion => 1;
        public void Configure(IModuleRegistration registration) => registration.Provide<IApplication, SlowModule>(Lifetime.Process);
        public Type StateType => typeof(List<int>);
        public object Create() => new List<int>();
        public void Validate(object state) { }
        public TaskCompletionSource Started { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public TaskCompletionSource Release { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);
        public IReadOnlyDictionary<string, IOperation> Operations => new Dictionary<string, IOperation>
        {
            ["slow"] = new Operation<List<int>, int>((_, _, _) => true, (list, _, number, _) =>
            {
                Started.TrySetResult();
                Release.Task.Wait(TimeSpan.FromSeconds(10));
                list.Add(number);
                return number;
            })
        };
    }

    [Fact]
    public async Task Slow_handler_isolated_from_other_instances_and_late_result_cannot_commit()
    {
        using var root = new ProfileBuilder().Add(new SlowModule()).Add(new ExecutionModule()).Build().Start();
        var app = (SlowModule)root.Get<IApplication>();
        var store = new MemoryStore();
        await using var slow = new Instance(root, Key with { Application = "slow" }, "v1", First, store,
            new LocalAccess(), false, capacity: 1, timeout: TimeSpan.FromSeconds(2));
        await using var normal = Start(store);
        var task = slow.Invoke("user", Cmd("slow", 1));
        try
        {
            await app.Started.Task.WaitAsync(TimeSpan.FromSeconds(5));
            Assert.Equal(Failure.Overloaded, (await slow.Invoke("user", Cmd("slow", 2))).Error);
            await Seed(normal);
            Assert.Equal(Failure.Canceled, (await task.WaitAsync(TimeSpan.FromSeconds(6))).Error);
        }
        finally { app.Release.TrySetResult(); }
        Assert.Equal("[]", slow.Export("operator").State);
    }
}
