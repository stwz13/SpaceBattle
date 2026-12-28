using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class ExtensibleServerHostTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Initial_And_Added_Threads_Use_Registered_Inbox_And_Scheduler_Factories(bool priorityQueues)
    {
        var options = new ServerOptions
        {
            ModuleSettings = new JwtOptions { Secret = AuthenticationTests.Secret }.AsSettings(),
            Threads = { ThreadCount = 1 },
            Queues = { InboxCapacity = 8, PriorityQueues = priorityQueues },
            World = { Games = ["demo"] }
        };
        var inboxes = new List<ICommandQueue>();
        var schedulers = new List<RecordingScheduler>();
        var module = new ConfigureServerExtension(registration =>
        {
            registration.UseThreadInboxFactory(capacity =>
            {
                Assert.Equal(8, capacity);
                var inbox = new BlockingCommandQueue(capacity);
                inboxes.Add(inbox);
                return inbox;
            });
            registration.UseThreadSchedulerFactory(() =>
            {
                var scheduler = new RecordingScheduler(new QueueScheduler());
                schedulers.Add(scheduler);
                return scheduler;
            });
        });
        var app = JwtServerComposition.Create(options, new MemorySnapshotStore(new()), null, null, [module]);
        await app.Start().WaitAsync(Timeout);
        try
        {
            var host = Assert.IsAssignableFrom<IManagedGameHost>(app.Runtime.Find("demo"));
            await host.Enqueue(() => { }).WaitAsync(Timeout);
            Assert.True(Assert.Single(schedulers).Scheduled > 0);

            await app.Runtime.Rebalancing!.AddThread().WaitAsync(Timeout);
            Assert.Equal(2, schedulers.Count);
            Assert.Equal(2, inboxes.Count);
            Assert.NotSame(schedulers[0], schedulers[1]);
            Assert.NotSame(inboxes[0], inboxes[1]);
        }
        finally { await app.Stop().WaitAsync(Timeout); }
    }
}
