namespace SpaceBattle.Lib;

public sealed class StoppedHostPhase : IHostPhase
{
    public static IHostPhase Instance { get; } = new StoppedHostPhase();
    private StoppedHostPhase() { }
    public string Name => "Stopped";
}
