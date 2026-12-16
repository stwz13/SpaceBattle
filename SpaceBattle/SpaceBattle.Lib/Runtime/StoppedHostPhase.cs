namespace SpaceBattle.Lib;

internal sealed class StoppedHostPhase : IHostPhase
{
    public GameHostState State => GameHostState.Stopped;

}
