namespace SpaceBattle.Lib;

public sealed class RunningHostPhase : IHostPhase
{
    public static IHostPhase Instance { get; } = new RunningHostPhase();
    private RunningHostPhase() { }
    public string Name => "Running";
    public bool CanExecute => true;
    public bool CanBeginMove => true;
    public bool HasLocalOwner => true;
    public IHostPhase BeginMove() => MovingHostPhase.Instance;
    public IHostPhase Resume() => this;
}
