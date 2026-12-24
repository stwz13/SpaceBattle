using Adapters.Execution;
using Applications.Booking;
using Platform.Contracts;

namespace Platform.Tests;

public sealed class BookingTests
{
    [Fact]
    public async Task Reservations_survive_restart_and_only_the_owner_can_release_a_room()
    {
        await using var root = await new ProfileBuilder().Add(new ExecutionModule()).Add(new BookingModule())
            .Build().StartAsync();
        var store = new MemoryStore();
        Instance Open() => new(root, new Address("room-booking", "demo", "one"), "v1", new Owner("a", 1),
            store, new LocalAccess(), false);
        var slot = new Slot("A", new DateOnly(2030, 5, 7));
        Request Command(string name, string room = "A") => new(Guid.NewGuid(), name, Wire.Write(slot with { Room = room }));
        var reserve = Command("Reserve");
        await using (var first = Open())
        {
            var reply = await first.Invoke("alice", reserve);
            Assert.Null(reply.Error);
            Assert.Equal(reply, await first.Invoke("alice", reserve));
            Assert.Equal(Failure.Conflict, (await first.Invoke("bob", Command("Reserve", " a "))).Error);
            Assert.Equal(Failure.InvalidInput, (await first.Invoke("bob", Command("Reserve", " "))).Error);
            first.ValidateSnapshot("operator", first.Export("operator"));
        }
        await using var second = Open();
        second.Recover();
        Assert.Equal(Failure.Forbidden, (await second.Invoke("bob", Command("Cancel"))).Error);
        Assert.Equal(Failure.Forbidden, (await second.Invoke("bob", Command("Cancel", "B"))).Error);
        Assert.Equal("[]", (await second.Invoke("bob", Command("MyBookings"))).Value);
        Assert.Equal(Wire.Write(new[] { slot }), (await second.Invoke("alice", Command("MyBookings"))).Value);
        Assert.Null((await second.Invoke("alice", Command("Cancel"))).Error);
        Assert.Null((await second.Invoke("bob", Command("Reserve"))).Error);
    }

    [Fact]
    public void Recovery_rejects_invalid_slots_and_missing_owners()
    {
        IApplication app = new BookingApplication([]);
        var slot = new Slot("A", new DateOnly(2030, 5, 7));
        void Reject(string key, Reservation item) => Assert.Throws<Rejection>(() =>
            app.Validate(new Schedule { [key] = item }));
        Reject("key", null!);
        Reject("key", new(null!, "bob"));
        Reject("wrong", new(slot, "bob"));
        Reject(slot.Key(), new(slot, " "));
        Assert.Throws<Rejection>(() => (slot with { Day = default }).Key());
    }
}
