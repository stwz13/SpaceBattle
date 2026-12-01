using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed class BattleResultStoreTests
{
    [Fact]
    public void The_Archive_Rejects_Active_Battles_And_Invalid_Stored_Records()
    {
        var storage = new MemorySnapshotStore(new());
        IBattleResultStore archive = new SnapshotBattleResultStore(storage);
        Assert.Null(archive.Find("missing"));
        Assert.Throws<ArgumentException>(() => archive.Save("active", new BattleOutcome(true, false, null)));
        storage.Save("corrupt", "null");
        Assert.Throws<FormatException>(() => archive.Find("corrupt"));
        var result = new BattleOutcome(true, true, "p1");
        archive.Save("finished", result);
        Assert.Equal(result, archive.Find("finished"));
    }

    [Fact]
    public void The_Server_Rejects_A_Shared_Path_For_Results_And_Snapshots()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        Assert.Throws<ArgumentException>(() => BattleArchiveConfiguration.Open(path, path));
    }
}
