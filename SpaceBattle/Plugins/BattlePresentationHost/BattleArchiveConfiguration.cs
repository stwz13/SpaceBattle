namespace SpaceBattle.Lib;

public static class BattleArchiveConfiguration
{
    public static IBattleResultStore? Open(string snapshotPath, string? resultsPath)
    {
        if (string.IsNullOrWhiteSpace(resultsPath)) return null;
        var path = Path.GetFullPath(resultsPath);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        if (string.Equals(path, Path.GetFullPath(snapshotPath), comparison))
            throw new ArgumentException("Battle results and game snapshots require separate paths.");
        return new SnapshotBattleResultStore(new FileSnapshotStore(path, new object()));
    }
}
