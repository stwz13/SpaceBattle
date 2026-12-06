namespace SpaceBattle.Lib;

/// <summary>Resources released off the game thread before a paused game can be transferred.</summary>
public interface IGameSuspensionCleanup
{
    Task SuspensionCleanup { get; }
}
