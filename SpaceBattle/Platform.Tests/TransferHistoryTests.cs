using Adapters.Execution;
using Platform.Contracts;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    [Fact]
    public async Task History_verifies_intermediate_states_and_rejects_broken_links()
    {
        var store = new MemoryStore();
        await using var a = Start(store);
        await using var b = Start(store, Second);
        var third = new Owner("third", 3);
        await using var c = Start(store, third);
        await Seed(a);
        var first = a.Prepare("operator", Guid.NewGuid(), Second.Node);
        Assert.True((await a.Invoke("alice", Pay(10))).Pending);
        b.TakeOver("operator", first);
        var second = b.Prepare("operator", Guid.NewGuid(), third.Node);
        c.TakeOver("operator", second);
        Assert.Null((await c.Invoke("alice", Pay(25))).Error);
        await using var restored = Start(new MemoryStore(), third);
        var snapshot = c.Export("operator");
        restored.Restore("operator", snapshot);
        restored.Restore("operator", snapshot);
        await Balances(restored, 9965, 35);

        void Reject(Move changed)
        {
            var invalid = c.Export("operator");
            invalid.Decisions[second.Id] = changed;
            Assert.Throws<InvalidDataException>(() => restored.Restore("operator", invalid));
        }

        Reject(second with { Id = Guid.NewGuid() });
        Reject(second with { Source = Second with { Node = "unknown" } });
        Reject(second with { Target = "unknown" });
        Reject(second with { Position = first.Position - 1 });
        Reject(second with { Position = long.MaxValue });
        Reject(second with { Digest = "wrong" });
        var missing = c.Export("operator");
        missing.Decisions.Remove(first.Id);
        Assert.Throws<InvalidDataException>(() => restored.Restore("operator", missing));
        await Balances(restored, 9965, 35);
    }

    [Theory]
    [InlineData("Transfer", 99, "{}")]
    [InlineData("Unknown", 1, "{}")]
    [InlineData("Transfer", 1, "invalid")]
    [InlineData("GetBalance", 1, "{}")]
    public async Task Failed_and_pending_commands_must_match_the_profile(string name, int schema, string input)
    {
        await using var source = Start(new MemoryStore());
        await Seed(source);
        var snapshot = source.Export("operator");
        var request = new Request(Guid.NewGuid(), name, input, schema);
        var entry = new Message("alice", request, Wire.Hash(request));
        snapshot.Entries.Add(entry);
        var store = new MemoryStore();
        await using var target = Start(store);
        Assert.Throws<InvalidDataException>(() => target.Restore("operator", snapshot));
        snapshot.Entries[^1] = entry with { Result = new Reply(request.Id, 3, Error: Failure.Internal) };
        snapshot.Quarantined = true;
        Assert.Throws<InvalidDataException>(() => target.Restore("operator", snapshot));
        Assert.True(store.Transact<bool>(Key, journal => (journal == null, null)));
    }
}
