namespace SpaceBattle.Lib;

public static class BattleArchiveConfiguration
{
    public static IBattleResultStore? Open(string snapshotPath, string? resultsPath)
    {
        if (string.IsNullOrWhiteSpace(resultsPath)) return null;
        var path = Path.GetFullPath(resultsPath);
        if (Path.GetRelativePath(Path.GetFullPath(snapshotPath), path) == ".")
            throw new ArgumentException("Battle results and game snapshots require separate paths.");
        return new SnapshotBattleResultStore(new FileSnapshotStore(path, new object()));
    }
}
