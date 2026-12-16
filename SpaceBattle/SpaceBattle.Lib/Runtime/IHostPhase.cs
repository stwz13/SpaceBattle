namespace SpaceBattle.Lib;

internal interface IHostPhase
{
    GameHostState State { get; }
    IHostPhase BeginMove() => throw new InvalidOperationException("The game is not running.");
    IHostPhase Resume() => throw new InvalidOperationException("The game no longer belongs to this host.");
    IHostPhase MarkMoved() => throw new InvalidOperationException("The game has no active transfer.");
}
