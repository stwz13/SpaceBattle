namespace SpaceBattle.Lib;

// Compatibility only. New services must use the Plugins namespace.
internal static class LegacyServiceExports
{
    internal static bool IsShared(string key) => key == "World.State.ProjectileLifecycle";

    internal static bool IsTransient(string key) =>
        key is "World.State.ShipClassifier" or "World.State.ProjectileCollisionDetector" or "Battle.Progress";
}
