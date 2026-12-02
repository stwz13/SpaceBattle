namespace SpaceBattle.Lib;

public sealed class GameHostLifecycle(object gate) : IGameHostLifecycle
{
    private readonly object _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    private GameHostState _state;
    public GameHostState State { get { lock (_gate) return _state; } }
    public void BeginMove()
    {
        lock (_gate)
        {
            if (_state != GameHostState.Running) throw new InvalidOperationException("The game is not running.");
            _state = GameHostState.Moving;
        }
    }
    public void Resume() { lock (_gate) _state = GameHostState.Running; }
    public void MarkMoved() { lock (_gate) _state = GameHostState.Moved; }
    public void Stop() { lock (_gate) _state = GameHostState.Stopped; }
}
