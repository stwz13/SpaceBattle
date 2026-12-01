namespace SpaceBattle.Lib;

public sealed partial class ServerOptions
{
    public int ThreadCount { get; set; } = 2;
    public int InboxCapacity { get; set; } = 1024;
    public int RingReplicas { get; set; } = 64;
    public int QuantumMilliseconds { get; set; } = 10;
    public bool PriorityQueues { get; set; } = true;
    public double? LoadTolerance { get; set; }
    public int LoadProbes { get; set; } = 16;
    public string[] Games { get; set; } = [];
    public string[] AllowedCommands { get; set; } = [];
    public Dictionary<string, string[]> ItemKinds { get; set; } = [];
    public string? ItemKindDefinitionsPath { get; set; }
    public Dictionary<string, string> CommandTargets { get; set; } = [];
    public Dictionary<string, PlayerAccessOptions> Players { get; set; } = [];
    public Dictionary<string, string[]> CommandAccessRules { get; set; } = [];
    public bool SnapshotOnStop { get; set; }
    public bool RestoreOnStart { get; set; }
    public string SnapshotPath { get; set; } = "data/server-snapshot.json";
    public Dictionary<string, string[]> OptionalItemProperties { get; set; } = [];
    public IServerModuleSettings? ModuleSettings { get; set; }
    internal ServerOptions Copy() => (ServerOptions)MemberwiseClone();
    public string JwtIssuer { get; set; } = "SpaceBattle";
    public string JwtAudience { get; set; } = "Players";
    public string JwtSecret { get; set; } = "";
}
