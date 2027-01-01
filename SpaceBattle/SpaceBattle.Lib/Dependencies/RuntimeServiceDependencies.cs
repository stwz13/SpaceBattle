namespace SpaceBattle.Lib;

public static partial class RuntimeServiceDependencies
{
    internal const string ActivateGame = "Games.Activate";
    public const string SnapshotStore = "Server.SnapshotStore";
    public const string Registry = "Server.GameRegistry";
    public const string Lifecycle = "Server.LifecycleGate";
    public const string Restore = "Server.RestoreGame";
    public const string HostFactory = "Server.GameHostFactory";
    internal const string RebalanceRoute = "Server.RebalanceRoute";
}
