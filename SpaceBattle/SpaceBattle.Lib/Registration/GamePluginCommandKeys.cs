namespace SpaceBattle.Lib;

internal static class GamePluginCommandKeys
{
    public static bool Allows(string key) =>
        key == key.Trim() && key != RuntimeDependencies.SnapshotAndStopCommand
        && !key.StartsWith("World.State.", StringComparison.Ordinal)
        && (key.StartsWith("Commands.", StringComparison.Ordinal)
            || key.StartsWith("Context.", StringComparison.Ordinal)
            || key.StartsWith("Messages.Command.", StringComparison.Ordinal)
            || key.StartsWith("World.", StringComparison.Ordinal)
            || key.StartsWith("Battle.", StringComparison.Ordinal)
            || key.StartsWith("Movement.", StringComparison.Ordinal)
            || key.StartsWith("Plugins.", StringComparison.Ordinal)
            || (key.StartsWith("GameRules.Steps.", StringComparison.Ordinal) && key.EndsWith(".Create", StringComparison.Ordinal)));
}
