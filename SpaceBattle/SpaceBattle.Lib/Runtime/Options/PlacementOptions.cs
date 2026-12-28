namespace SpaceBattle.Lib;

public sealed record PlacementOptions
{
    public double? LoadTolerance { get; set; }
    public int LoadProbes { get; set; } = 16;
}
