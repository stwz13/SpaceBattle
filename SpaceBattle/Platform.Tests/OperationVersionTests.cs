using Adapters.Execution;
using Applications.Booking;
using Platform.Contracts;

namespace Platform.Tests;

public sealed class OperationVersionTests
{
    [Fact]
    public async Task Extra_schema_is_used_for_execution_and_recovery()
    {
        await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Add(new BookingModule())
            .Add(new BookingVersions()).Build().StartAsync();
        var store = new MemoryStore();
        Instance Open() => new(root, new Address("booking", "demo", "one"), "v2", new Owner("a", 1),
            store, new LocalAccess(), false);
        var reserve = new Request(Guid.NewGuid(), "Reserve", Wire.Write("A"), 2);
        await using (var first = Open())
        {
            Assert.Equal(Failure.InvalidInput, (await first.Invoke("alice", reserve with { Schema = 0 })).Error);
            var result = await first.Invoke("alice", reserve);
            Assert.Equal("2", result.Value);
            Assert.Equal(Failure.UnknownCommand, (await first.Invoke("alice", reserve with { Name = "GetOperation" })).Error);
            Assert.Equal(result, await first.Invoke("alice", reserve));
            Assert.Equal(Failure.UnknownCommand, (await first.Invoke("alice", reserve with { Schema = 4 })).Error);
            Assert.Equal(Failure.Conflict, (await first.Invoke("alice", reserve with { Id = Guid.NewGuid(), Schema = 3 })).Error);
            var original = reserve with { Schema = 1, Arguments = Wire.Write(new Slot("B", new DateOnly(2030, 5, 7))) };
            Assert.Equal(Failure.Conflict, (await first.Invoke("alice", original)).Error);
            Assert.Null((await first.Invoke("alice", original with { Id = Guid.NewGuid() })).Error);
        }
        await using var second = Open();
        second.Recover();
        var list = await second.Invoke("alice", new Request(Guid.NewGuid(), "MyBookings", "{}"));
        Assert.Equal(2, Wire.Read<Slot[]>(list.Value!).Length);
        var app = root.Get<IApplication>();
        var version = root.GetAll<OperationVersion>().Single(item => item.Schema == 2);
        Assert.Throws<InvalidOperationException>(() => new OperationCatalog(app, [version with { Schema = 1 }]));
        Assert.Throws<InvalidOperationException>(() => new OperationCatalog(app, [version with { Name = "missing" }]));
        Assert.Throws<ArgumentException>(() => new OperationCatalog(app, [version, version]));
    }
}
