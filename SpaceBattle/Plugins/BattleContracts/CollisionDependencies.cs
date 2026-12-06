namespace SpaceBattle.Lib;

public static class CollisionDependencies
{
    public static GamePluginService<ICollisionPairDetector> PairDetector { get; } =
        GamePluginService<ICollisionPairDetector>.Declare("Plugins.Collisions.PairDetector");

    public static GamePluginService<IFrameCollisionDetector> FrameDetector { get; } =
        GamePluginService<IFrameCollisionDetector>.Declare("Plugins.Collisions.FrameDetector");
}
