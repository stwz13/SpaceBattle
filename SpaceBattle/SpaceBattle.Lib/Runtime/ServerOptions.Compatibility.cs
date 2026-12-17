namespace SpaceBattle.Lib;

public sealed partial class ServerOptions
{
    public int ThreadCount { get => Threads.ThreadCount; set => Threads.ThreadCount = value; }
    public int InboxCapacity { get => Queues.InboxCapacity; set => Queues.InboxCapacity = value; }
    public bool PriorityQueues { get => Queues.PriorityQueues; set => Queues.PriorityQueues = value; }
    public int QuantumMilliseconds { get => Scheduling.QuantumMilliseconds; set => Scheduling.QuantumMilliseconds = value; }
    public int RingReplicas { get => Placement.RingReplicas; set => Placement.RingReplicas = value; }
    public double? LoadTolerance { get => Placement.LoadTolerance; set => Placement.LoadTolerance = value; }
    public int LoadProbes { get => Placement.LoadProbes; set => Placement.LoadProbes = value; }
    public string[] AllowedCommands { get => Authorization.AllowedCommands; set => Authorization.AllowedCommands = value; }
    public Dictionary<string, string> CommandTargets { get => Authorization.CommandTargets; set => Authorization.CommandTargets = value; }
    public Dictionary<string, PlayerAccessOptions> Players { get => Authorization.Players; set => Authorization.Players = value; }
    public Dictionary<string, string[]> CommandAccessRules { get => Authorization.CommandAccessRules; set => Authorization.CommandAccessRules = value; }
    public bool SnapshotOnStop { get => Snapshots.SnapshotOnStop; set => Snapshots.SnapshotOnStop = value; }
    public bool RestoreOnStart { get => Snapshots.RestoreOnStart; set => Snapshots.RestoreOnStart = value; }
    public string SnapshotPath { get => Snapshots.SnapshotPath; set => Snapshots.SnapshotPath = value; }
    public string[] Games { get => World.Games; set => World.Games = value; }
    public Dictionary<string, string[]> ItemKinds { get => World.ItemKinds; set => World.ItemKinds = value; }
    public string? ItemKindDefinitionsPath { get => World.ItemKindDefinitionsPath; set => World.ItemKindDefinitionsPath = value; }
    public Dictionary<string, string[]> OptionalItemProperties { get => World.OptionalItemProperties; set => World.OptionalItemProperties = value; }

    public string JwtIssuer { get; set; } = "SpaceBattle";
    public string JwtAudience { get; set; } = "Players";
    public string JwtSecret { get; set; } = "";
}
