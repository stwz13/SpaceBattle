namespace SpaceBattle.Lib;

public sealed class MovingHostPhase : IHostPhase
{
    public static IHostPhase Instance { get; } = new MovingHostPhase();
    private MovingHostPhase() { }
    public string Name => "Moving";
    public bool HasLocalOwner => true;
    public bool TransferPending => true;
    public IHostPhase Resume() => RunningHostPhase.Instance;
    public IHostPhase MarkMoved() => MovedHostPhase.Instance;
}
