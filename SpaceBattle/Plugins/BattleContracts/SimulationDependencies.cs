namespace SpaceBattle.Lib;

public static partial class SimulationDependencies
{
    public static GamePluginService<ISimulationClock> Clock { get; } =
        GamePluginService<ISimulationClock>.Declare("Plugins.Battle.SimulationClock");
}
