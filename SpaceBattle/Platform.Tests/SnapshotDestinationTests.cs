using Adapters.Execution;
using Applications.Ledger;
using Platform.Contracts;

namespace Platform.Tests;

public sealed partial class ExecutionTests
{
    [Fact]
    public async Task Snapshot_export_preserves_the_journal_and_its_companion_files()
    {
        var store = new FileStore(_directory);
        var snapshots = new ModuleSnapshots(_root.Get<IApplication>());
        await using var source = Start(store);
        await Seed(source);
        var original = source.Export("operator");
        var codec = new JsonCheckpoint();
        var file = Path.Combine(_directory, ".", Wire.Hash(Key));
        foreach (var target in new[] { file, file + ".previous", file + ".lock" })
        {
            var bytes = File.ReadAllBytes(target);
            Assert.Throws<IOException>(() => snapshots.Save(target, original, codec));
            Assert.Equal(bytes, File.ReadAllBytes(target));
        }
        Assert.Throws<IOException>(() => snapshots.Save(file.ToLowerInvariant(), original, codec));
        Assert.Throws<IOException>(() => snapshots.Save(file + ":stream", original, codec));
        await using var restarted = Start(new FileStore(_directory));
        Assert.Equal(4, (await restarted.Invoke("alice", Pay(10))).Version);
        await Balances(restarted, 9990, 10);
    }

    [Fact]
    public async Task Snapshot_export_rejects_linked_backup_without_touching_the_destination()
    {
        await using var source = Start(new MemoryStore());
        await Seed(source);
        var path = Path.Combine(_directory, "backup");
        var other = Path.Combine(_directory, "other");
        File.WriteAllText(other, "untouched");
        try { File.CreateSymbolicLink(path + ".previous", other); }
        catch (IOException ex) when (OperatingSystem.IsWindows() && (ex.HResult & 0xffff) == 1314)
        {
            // This Windows account lacks SeCreateSymbolicLinkPrivilege. Linux CI runs the link assertion.
            return;
        }
        Assert.Throws<IOException>(() => Checkpoints.Save(path, source.Export("operator"), new JsonCheckpoint()));
        Assert.Equal("untouched", File.ReadAllText(other));
        Assert.False(File.Exists(path));
    }
}
