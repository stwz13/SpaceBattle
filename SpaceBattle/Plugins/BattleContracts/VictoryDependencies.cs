namespace SpaceBattle.Lib;

public static partial class VictoryDependencies
{
    public static GamePluginService<IRestorableBattleProgressTracker> Tracker { get; } =
        GamePluginService<IRestorableBattleProgressTracker>.Declare("Plugins.Battle.VictoryTracker");
}
