using Adapters.Execution;
using Platform.Contracts;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    [Theory, InlineData(false), InlineData(true)]
    public async Task Canceled_id_cannot_be_reused_after_restart_or_restore(bool restore)
    {
        var store = new FileStore(_directory);
        await using var source = Start(store);
        await Seed(source);
        var move = source.Prepare("operator", Guid.NewGuid(), Second.Node);
        source.Cancel("operator", move.Id);
        IJournalStore target = restore ? new MemoryStore() : new FileStore(_directory);
        await using var restarted = Start(target);
        if (restore)
        {
            var path = Path.Combine(_directory, "archive");
            var codec = new JsonCheckpoint();
            var snapshots = new ModuleSnapshots(_root.Get<IApplication>());
            snapshots.Save(path, source.Export("operator"), codec);
            restarted.Restore("operator", snapshots.Read(path, codec));
        }
        await using var other = Start(target, Second);
        restarted.Cancel("operator", move.Id);
        Assert.Throws<Rejection>(() => restarted.Prepare("operator", move.Id, Second.Node));
        Assert.Throws<Rejection>(() => other.TakeOver("operator", move));
        Assert.Throws<Rejection>(() => other.ResumeTransfer("operator", move.Id));
        var next = restarted.Prepare("operator", Guid.NewGuid(), Second.Node);
        restarted.Cancel("operator", move.Id);
        other.TakeOver("operator", next);
        await Balances(other, 10000, 0);
        var conflicting = other.Export("operator");
        conflicting.CanceledTransfers!.Add(next.Id);
        Assert.Throws<InvalidDataException>(() => other.ValidateSnapshot("operator", conflicting));
    }

    [Theory, InlineData(false), InlineData(true)]
    public async Task Inconsistent_flags_are_rejected_before_publication(bool disk)
    {
        await using var a = Start(new MemoryStore());
        await Seed(a);
        IJournalStore store = disk ? new FileStore(_directory) : new MemoryStore();
        await using var b = Start(store);
        var snapshot = a.Export("operator");
        var pay = Pay(10);
        snapshot.Entries.Add(new Message("alice", pay, Wire.Hash(pay), Delivered: true));
        Assert.Throws<InvalidDataException>(() => b.Restore("operator", snapshot));
        Assert.True(store.Transact<bool>(Key, j => (j == null, null)));
        snapshot.Entries[^1] = snapshot.Entries[^1] with { Result = new Reply(pay.Id, 3, Error: Failure.InvalidInput) };
        Assert.Throws<InvalidDataException>(() => b.Restore("operator", snapshot));
        snapshot.Entries.RemoveAt(3);
        snapshot.Quarantined = true;
        Assert.Throws<InvalidDataException>(() => b.Restore("operator", snapshot));
        snapshot.Quarantined = false;
        snapshot.Entries.Add(new Message("alice", pay, Wire.Hash(pay)));
        b.Restore("operator", snapshot);
        var ids = new HashSet<string>();
        b.Deliver(new CallbackSink(id => Assert.True(ids.Add(id))));
        Assert.Equal(4, ids.Count);
        await Balances(b, 9990, 10);
        var invalid = b.Export("operator");
        invalid.Quarantined = true;
        Assert.Throws<InvalidDataException>(() => b.Restore("operator", invalid));
        await Balances(b, 9990, 10);
    }

    [Fact]
    public async Task Migration_leaves_adjacent_source_and_existing_destination_intact()
    {
        await using var a = Start(new MemoryStore());
        await Seed(a);
        var snapshots = new ModuleSnapshots(_root.Get<IApplication>());
        var codec = new JsonCheckpoint();
        var path = Path.Combine(_directory, "target");
        var source = path + ".new";
        Checkpoints.Save(source, a.Export("operator"), codec);
        var original = File.ReadAllBytes(source);
        var journal = Checkpoints.Read(source, codec);
        a.ValidateSnapshot("operator", journal);
        snapshots.Save(path, journal, codec, createOnly: true);
        var published = File.ReadAllBytes(path);
        Assert.Equal(original, File.ReadAllBytes(source));
        Assert.Equal(journal.State, snapshots.Read(path, codec).State);
        Assert.Throws<IOException>(() => snapshots.Save(path, journal, codec, createOnly: true));
        Assert.Equal(published, File.ReadAllBytes(path));
    }
}
