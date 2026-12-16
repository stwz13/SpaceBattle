namespace SpaceBattle.Lib;

// Compatibility only. New services must use the Plugins namespace.
internal static class LegacyServiceExports
{
    internal static bool Contains(string key) =>
        key is "World.State.ShipClassifier" or "World.State.ProjectileCollisionDetector" or "Battle.Progress";
}
