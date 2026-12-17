namespace SpaceBattle.Lib;

public sealed partial class ServerOptions
{
    public ThreadOptions Threads { get; } = new();
    public QueueOptions Queues { get; } = new();
    public SchedulerOptions Scheduling { get; } = new();
    public PlacementOptions Placement { get; } = new();
    public AuthorizationOptions Authorization { get; } = new();
    public SnapshotOptions Snapshots { get; } = new();
    public WorldOptions World { get; } = new();
    public IServerModuleSettings? ModuleSettings { get; set; }
}
