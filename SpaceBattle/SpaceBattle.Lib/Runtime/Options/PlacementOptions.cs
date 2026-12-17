namespace SpaceBattle.Lib;

public sealed record PlacementOptions
{
    public int RingReplicas { get; set; } = 64;
    public double? LoadTolerance { get; set; }
    public int LoadProbes { get; set; } = 16;
}
