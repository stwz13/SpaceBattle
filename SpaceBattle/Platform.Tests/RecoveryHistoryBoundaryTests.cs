using Adapters.Execution;
using Platform.Contracts;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    [Fact]
    public async Task Validation_rejects_malformed_preparations_before_attempting_a_transfer()
    {
        var store = new MemoryStore();
        await using var a = Start(store);
        await using var b = Start(store, Second);
        await Seed(a);
        var previous = a.Prepare("operator", Guid.NewGuid(), Second.Node);
        b.TakeOver("operator", previous);
        var next = b.Prepare("operator", Guid.NewGuid(), First.Node);
        var snapshot = b.Export("operator");

        void Reject(Move invalid)
        {
            snapshot.Preparing = invalid;
            var error = Assert.Throws<InvalidDataException>(() => b.ValidateSnapshot("operator", snapshot));
            Assert.Equal("Invalid prepared transfer.", error.Message);
        }

        Reject(next with { Id = Guid.Empty });
        Reject(next with { Source = First });
        Reject(next with { Target = Second.Node });
        Reject(next with { Target = " " });
        Reject(next with { Position = -1 });
        Reject(next with { Position = next.Position + 1 });
        Reject(next with { Digest = "missing" });
        Reject(next with { Id = previous.Id });
        Assert.Equal(next, b.Export("operator").Preparing);
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Restore_requires_the_same_decisions_as_the_verified_snapshot(bool remove)
    {
        var store = new MemoryStore();
        await using var a = Start(store);
        await using var b = Start(store, Second);
        await Seed(a);
        var move = a.Prepare("operator", Guid.NewGuid(), Second.Node);
        b.TakeOver("operator", move);
        var snapshot = b.Export("operator");
        var live = b.Export("operator");
        if (remove) live.Decisions.Clear();
        else live.Decisions[move.Id] = move with { Digest = "changed" };
        store.Transact<bool>(Key, _ => (true, live));
        var error = Assert.Throws<InvalidDataException>(() => b.Restore("operator", snapshot));
        Assert.Contains("verified prefix", error.Message);
        Assert.Equal(Wire.Hash(live), Wire.Hash(b.Export("operator")));
    }

    [Fact]
    public async Task Pending_command_cannot_substantiate_a_transfer_digest()
    {
        await using var a = Start(new MemoryStore());
        await using var b = Start(new MemoryStore(), Second);
        await Seed(a);
        var snapshot = a.Export("operator");
        var request = Pay(10);
        snapshot.Entries.Add(new Message("alice", request, Wire.Hash(request)));
        var move = new Move(Guid.NewGuid(), First, Second.Node, snapshot.Entries.Count, "unverified");
        snapshot.Owner = Second;
        snapshot.Decisions.Add(move.Id, move);
        var error = Assert.Throws<InvalidDataException>(() => b.Restore("operator", snapshot));
        Assert.Equal("Unverified transfer state.", error.Message);
        snapshot.Decisions[move.Id] = move with { Digest = Wire.Hash(snapshot.State) };
        b.Restore("operator", snapshot);
        await Balances(b, 9990, 10);
    }

    [Fact]
    public async Task Validation_rejects_missing_messages_and_mismatched_failure_versions()
    {
        await using var a = Start(new MemoryStore());
        await Seed(a);
        var snapshot = a.Export("operator");
        snapshot.Entries.Add(null!);
        Assert.Throws<InvalidDataException>(() => a.ValidateSnapshot("operator", snapshot));
        snapshot.Entries[^1] = new Message("alice", null!, "missing");
        Assert.Throws<InvalidDataException>(() => a.ValidateSnapshot("operator", snapshot));
        var request = Pay(10);
        var error = new Reply(request.Id, snapshot.Version, Error: Failure.Canceled);
        snapshot.Entries[^1] = new Message("alice", request, Wire.Hash(request), error);
        snapshot.Quarantined = true;
        a.ValidateSnapshot("operator", snapshot);
        snapshot.Entries[^1] = snapshot.Entries[^1] with { Result = error with { Version = snapshot.Version + 1 } };
        Assert.Throws<InvalidDataException>(() => a.ValidateSnapshot("operator", snapshot));
        snapshot.Entries.Clear();
        Assert.Throws<InvalidDataException>(() => a.ValidateSnapshot("operator", snapshot));
    }
}
