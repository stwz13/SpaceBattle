namespace SpaceBattle.Lib;

public sealed class MovedHostPhase : IHostPhase
{
    public static IHostPhase Instance { get; } = new MovedHostPhase();
    private MovedHostPhase() { }
    public string Name => "Moved";
    public bool ForwardsMessages => true;
    public IHostPhase MarkMoved() => this;
}
