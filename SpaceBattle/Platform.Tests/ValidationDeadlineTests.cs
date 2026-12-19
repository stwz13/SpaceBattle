using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task Expired_validation_cannot_publish_or_deliver(bool disk)
    {
        await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Add(new SlowValidation()).Build().StartAsync();
        var validator = Assert.IsType<SlowValidation>(root.Get<IApplication>());
        IJournalStore store = disk ? new FileStore(_directory) : new MemoryStore();
        await using var api = new Instance(root, Key with { Application = "slow" }, "v1", First, store,
            new LocalAccess(), disk, timeout: TimeSpan.FromMilliseconds(500));
        var request = Cmd("add", 1);
        var limit = TimeSpan.FromSeconds(5);
        try
        {
            var call = api.Invoke("user", request);
            await validator.Entered.Task.WaitAsync(limit);
            var reply = await call.WaitAsync(limit);
            Assert.Equal(Failure.Canceled, reply.Error);
            Assert.Equal(reply, await api.Invoke("user", request));
        }
        finally { validator.Release.TrySetResult(); }
        await validator.Finished.Task.WaitAsync(limit);
        api.Recover();
        var journal = api.Export("operator");
        Assert.True(journal.Quarantined);
        Assert.Equal(0, journal.Version);
        Assert.Equal("[]", journal.State);
        Assert.Equal(Failure.Canceled, Assert.Single(journal.Entries).Result!.Error);
        api.Deliver(this);
        Assert.Empty(_events);
        api.ValidateSnapshot("operator", journal);
    }
}
