namespace SpaceBattle.Lib;

public sealed class GameHostLifecycle(object gate) : IGameHostLifecycle
{
    private readonly object _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    private IHostPhase _phase = new RunningHostPhase();

    public GameHostState State { get { lock (_gate) return _phase.State; } }
    public void BeginMove() { lock (_gate) _phase = _phase.BeginMove(); }
    public void Resume() { lock (_gate) _phase = _phase.Resume(); }
    public void MarkMoved() { lock (_gate) _phase = _phase.MarkMoved(); }
    public void Stop() { lock (_gate) _phase = new StoppedHostPhase(); }
}
