using Platform.Runtime;

namespace Platform.Tests;

public sealed class WorkerCompositionTests : IExceptionHandler
{
    void IExceptionHandler.Handle(ICommand command, Exception error) => throw error;

    [Fact]
    public async Task Builder_creates_independent_pools_and_uses_each_hosts_routes_for_dispatch_and_growth()
    {
        var rings = new List<IConsistentHashRing<IServerThread>>();
        var inboxes = new List<ICommandQueue>();
        var schedulers = new List<IScheduler>();
        var builder = new WorkerHostBuilder(1, 17, 19)
        {
            RouteFactory = replicas =>
            {
                Assert.Equal(19, replicas);
                var ring = new ConsistentHashRing<IServerThread>(new Sha256HashFunction(), replicas);
                rings.Add(ring);
                return ring;
            }
        }.WithPriority(true);
        builder.Factories.UseThreadInboxFactory(size =>
        {
            Assert.Equal(17, size);
            var inbox = new BlockingCommandQueue(size);
            inboxes.Add(inbox);
            return inbox;
        });
        builder.Factories.UseThreadSchedulerFactory(() =>
        {
            var scheduler = new QueueScheduler();
            schedulers.Add(scheduler);
            return scheduler;
        });

        await using var first = builder.Build();
        await using var second = builder.Build();
        Assert.Equal(new WorkerSettings(1, 17, 19, true), first.Settings);
        builder.Factories.UseThreadSchedulerFactory(() => throw new InvalidOperationException("New profile"));
        Assert.Equal(2, first.AddWorker());
        Assert.Equal(2, rings[0].Count);
        Assert.Equal(1, rings[1].Count);
        Assert.Equal(3, inboxes.Distinct().Count());
        Assert.Equal(3, schedulers.Distinct().Count());
        var binding = first.Attach(this);
        binding.Start();
        var target = rings[0].Find("a");
        Assert.Equal(target.ThreadId, binding.Find("a").ThreadId);
        Assert.Equal(target.ThreadId, await first.Workers.Run("a", () => Environment.CurrentManagedThreadId, default));
        await binding.SoftStop();
    }

    [Fact]
    public async Task Failed_evacuation_restores_route_and_a_retry_uses_the_same_placement_strategy()
    {
        var defaults = new WorkerHostBuilder(1, 16, 8);
        var placement = new RecordingPlacement(defaults.PlacementFactory());
        var builder = defaults with { PlacementFactory = () => placement };
        await using var host = builder.Build();
        var binding = host.Attach(this);
        binding.Start();
        binding.RegisterPlacement(() => new TestPlacement());
        Assert.True(placement.Session!.IsRunning);
        Assert.Equal(2, host.AddWorker());
        Assert.Equal(1, placement.Growths);
        var id = binding.Targets[1].Id;
        await Assert.ThrowsAsync<IOException>(() => host.RemoveWorker(id));
        Assert.Equal(2, binding.ThreadCount);
        Assert.Equal(1, await host.RemoveWorker(id));
        await host.Rebalance();
        Assert.Equal(3, placement.Attempts);
        await binding.SoftStop();
        Assert.True(placement.Session.Completion.IsCompletedSuccessfully);
    }

    private sealed class RecordingPlacement(IWorkerPlacement inner) : IWorkerPlacement
    {
        public IPlacementSession? Session { get; private set; }
        public int Growths { get; private set; }
        public int Attempts { get; private set; }

        public void Register(IPlacementSession session, Func<IPlacementLease> acquire)
        {
            Session = session;
            inner.Register(session, acquire);
        }

        public int Grow(Func<int> addWorker)
        {
            Growths++;
            return inner.Grow(addWorker);
        }

        public Task Rebalance() => ++Attempts == 1
            ? Task.FromException(new IOException("Placement refused"))
            : inner.Rebalance();
    }
}
