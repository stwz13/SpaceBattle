namespace SpaceBattle.Lib;

internal sealed class RunningHostPhase : IHostPhase
{
    public GameHostState State => GameHostState.Running;
    public IHostPhase BeginMove() => new MovingHostPhase();
    public IHostPhase Resume() => this;
}
