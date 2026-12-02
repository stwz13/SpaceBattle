namespace SpaceBattle.Lib;

public interface IRemoteServer
{
    void Send(IMessage message);
    /// <exception cref="TransferConflictException">The destination already hosts the game.</exception>
    Task<IGameArrival> Receive(string snapshot);
}

/// <summary>Receive prepares an inactive game. Commit atomically publishes it; Abort discards it.</summary>
public interface IGameArrival
{
    bool IsCommitted { get; }
    void Commit(IReadOnlyCollection<IMessage> buffered);
    void Abort();
}

public sealed class GameArrival(object gate, Action<IReadOnlyCollection<IMessage>> commit, Action abort) : IGameArrival
{
    private readonly object _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    private readonly Action<IReadOnlyCollection<IMessage>> _commit = commit ?? throw new ArgumentNullException(nameof(commit));
    private readonly Action _abort = abort ?? throw new ArgumentNullException(nameof(abort));
    private int _state;
    public bool IsCommitted { get { lock (_gate) return _state == 1; } }
    public void Commit(IReadOnlyCollection<IMessage> buffered)
    {
        lock (_gate)
        {
            if (_state == 1) return;
            if (_state == 2) throw new InvalidOperationException("The transfer was aborted.");
            _commit(buffered);
            _state = 1;
        }
    }
    public void Abort()
    {
        lock (_gate)
        {
            if (_state != 0) return;
            _abort();
            _state = 2;
        }
    }
}
