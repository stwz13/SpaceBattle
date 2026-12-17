namespace SpaceBattle.Lib;

public sealed class ServerOptions
{
    public ThreadOptions Threads { get; init; } = new();
    public QueueOptions Queues { get; init; } = new();
    public SchedulerOptions Scheduling { get; init; } = new();
    public PlacementOptions Placement { get; init; } = new();
    public AuthorizationOptions Authorization { get; init; } = new();
    public SnapshotOptions Snapshots { get; init; } = new();
    public WorldOptions World { get; init; } = new();
    public IServerModuleSettings? ModuleSettings { get; set; }
}
