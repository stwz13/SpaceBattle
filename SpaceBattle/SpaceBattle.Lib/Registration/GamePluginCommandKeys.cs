namespace SpaceBattle.Lib;

internal static class GamePluginCommandKeys
{
    public static bool Allows(string key) =>
        key == key.Trim() && key is not (WorldCollisionDependencies.MovementSegments or RuntimeDependencies.SnapshotAndStopCommand)
        && (key.StartsWith("Commands.", StringComparison.Ordinal)
            || key.StartsWith("Context.", StringComparison.Ordinal)
            || key.StartsWith("Messages.Command.", StringComparison.Ordinal)
            || key.StartsWith("World.", StringComparison.Ordinal)
            || key.StartsWith("Plugins.", StringComparison.Ordinal)
            || key is MovementDependencies.Start or MovementDependencies.Stop
            || (key.StartsWith("GameRules.Steps.", StringComparison.Ordinal) && key.EndsWith(".Create", StringComparison.Ordinal)));
}
