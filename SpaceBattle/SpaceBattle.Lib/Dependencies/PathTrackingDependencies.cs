namespace SpaceBattle.Lib;

public static partial class PathTrackingDependencies
{
    public static GamePluginService<Func<IGameItem, bool>> HasPendingPath { get; } = new("World.State.HasPendingPath");
}
