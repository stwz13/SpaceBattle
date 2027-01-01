namespace SpaceBattle.Lib;

public sealed class GameHostLifecycle(object gate, IHostPhase initialPhase) : IGameHostLifecycle
{
    private readonly object _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    private IHostPhase _phase = initialPhase ?? throw new ArgumentNullException(nameof(initialPhase));

    public GameHostLifecycle(object gate) : this(gate, RunningHostPhase.Instance) { }

    public IHostPhase State { get { lock (_gate) return _phase; } }
    public void BeginMove() { lock (_gate) _phase = _phase.BeginMove(); }
    public void Resume() { lock (_gate) _phase = _phase.Resume(); }
    public void MarkMoved() { lock (_gate) _phase = _phase.MarkMoved(); }
    public void Stop() { lock (_gate) _phase = _phase.Stop(); }
}
