using SpaceBattle.Lib;

namespace SpaceBattle.PluginTests;

internal sealed class EventClock : ISimulationClock
{
    public long Tick { get; set; }
    public int TickInRound => 1;
    public int TicksPerRound => 1;
}
