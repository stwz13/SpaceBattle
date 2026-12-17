namespace SpaceBattle.Lib;

public sealed record SnapshotOptions
{
    public bool SnapshotOnStop { get; set; }
    public bool RestoreOnStart { get; set; }
    public string SnapshotPath { get; set; } = "data/server-snapshot.json";
}
