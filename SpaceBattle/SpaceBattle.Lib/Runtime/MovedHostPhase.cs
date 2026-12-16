namespace SpaceBattle.Lib;

internal sealed class MovedHostPhase : IHostPhase
{
    public GameHostState State => GameHostState.Moved;
    public IHostPhase MarkMoved() => this;
}
