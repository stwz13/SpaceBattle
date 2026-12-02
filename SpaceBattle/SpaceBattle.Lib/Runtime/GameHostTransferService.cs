namespace SpaceBattle.Lib;

public sealed class GameHostTransferService(IGameHostLifecycle lifecycle, object gate,
    Func<Task<string>> pause, Func<IReadOnlyCollection<IMessage>, Task> resume) : IGameHostTransfer
{
    private readonly IGameHostLifecycle _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
    private readonly object _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    private readonly Func<Task<string>> _pause = pause ?? throw new ArgumentNullException(nameof(pause));
    private readonly Func<IReadOnlyCollection<IMessage>, Task> _resume = resume ?? throw new ArgumentNullException(nameof(resume));
    private List<IMessage>? _buffer;
    private int _limit;
    private IRemoteServer? _remote;
    private bool _committing;

    internal static IGameHostTransfer Create(IGameHostLifecycle lifecycle, object gate,
        Func<Task<string>> pause, Func<IReadOnlyCollection<IMessage>, Task> resume) =>
        new GameHostTransferService(lifecycle, gate, pause, resume);

    public IReadOnlyCollection<IMessage> Buffered { get { lock (_gate) return _buffer?.ToArray() ?? []; } }

    public bool TrySend(IMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        lock (_gate)
        {
            if (_lifecycle.State == GameHostState.Moved)
            {
                var remote = _remote ?? throw new InvalidOperationException("The moved game has no destination.");
                remote.Send(message);
                return true;
            }
            if (_lifecycle.State != GameHostState.Moving || _buffer is null) return false;
            if (_committing) throw new ServerOverloadedException("The game transfer is being committed.");
            if (_buffer.Count >= _limit) throw new ServerOverloadedException("The transfer buffer is full.");
            _buffer.Add(message);
            return true;
        }
    }
    public Task<string> Begin(List<IMessage> buffer, int limit)
    {
        ArgumentNullException.ThrowIfNull(buffer);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(limit);
        lock (_gate)
        {
            if (_lifecycle.State != GameHostState.Running) throw new InvalidOperationException("The game is not running.");
            _buffer = buffer;
            _limit = limit;
            return _pause();
        }
    }
    public void Commit(IGameArrival arrival, IRemoteServer remote)
    {
        ArgumentNullException.ThrowIfNull(arrival);
        ArgumentNullException.ThrowIfNull(remote);
        lock (_gate)
        {
            if (_lifecycle.State != GameHostState.Moving || _buffer is null)
                throw new InvalidOperationException("The game has no active transfer.");
            CommitBuffer(arrival.Commit);
            _remote = remote;
            _lifecycle.MarkMoved();
        }
    }
    public Task Cancel()
    {
        lock (_gate)
        {
            var resumed = _resume(_buffer?.ToArray() ?? []);
            _buffer = null;
            _lifecycle.Resume();
            return resumed;
        }
    }
    public void CompleteRelocation()
    {
        lock (_gate) { _buffer = null; _lifecycle.Resume(); }
    }

    public void CompleteRelocation(Action<IReadOnlyCollection<IMessage>> activate)
    {
        ArgumentNullException.ThrowIfNull(activate);
        lock (_gate)
        {
            CommitBuffer(activate);
            _lifecycle.Resume();
        }
    }

    private void CommitBuffer(Action<IReadOnlyCollection<IMessage>> complete)
    {
        _committing = true;
        try { complete(_buffer?.ToArray() ?? []); }
        finally { _committing = false; }
        _buffer = null;
    }
}
