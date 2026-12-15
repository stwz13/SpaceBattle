namespace SpaceBattle.Lib;

/// <summary>Logical progress in the current game. All counters are zero before the first step.</summary>
public interface ISimulationClock
{
    long Tick { get; }
    int TickInRound { get; }
    int TicksPerRound { get; }
}
