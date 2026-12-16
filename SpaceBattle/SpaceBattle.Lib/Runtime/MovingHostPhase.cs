namespace SpaceBattle.Lib;

internal sealed class MovingHostPhase : IHostPhase
{
    public GameHostState State => GameHostState.Moving;
    public IHostPhase Resume() => new RunningHostPhase();
    public IHostPhase MarkMoved() => new MovedHostPhase();
}
