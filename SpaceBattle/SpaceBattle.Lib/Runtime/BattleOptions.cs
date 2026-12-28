namespace SpaceBattle.Lib;

public sealed class BattleOptions
{
    public GameTransferOptions Transfers { get; init; } = new();
    public SchedulerOptions Scheduling { get; init; } = new();
    public PlacementOptions Placement { get; init; } = new();
    public AuthorizationOptions Authorization { get; init; } = new();
    public SnapshotOptions Snapshots { get; init; } = new();
    public WorldOptions World { get; init; } = new();
    public IBattleModuleSettings? ModuleSettings { get; set; }
}
