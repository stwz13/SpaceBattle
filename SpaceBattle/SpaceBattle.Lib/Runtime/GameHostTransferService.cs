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
    internal Func<int> Available { get; set; } = static () => int.MaxValue;
    private IRemoteServer? _remote;
    private IGameArrival? _uncertain;
    private bool _confirming;
    private bool _recovering;

    internal bool Frozen { get { lock (_gate) return _buffer is not null || _confirming; } }

    internal static GameHostTransferService Create(IGameHostLifecycle lifecycle, object gate,
        Func<Task<string>> pause, Func<IReadOnlyCollection<IMessage>, Task> resume) =>
        new GameHostTransferService(lifecycle, gate, pause, resume);

    public IReadOnlyCollection<IMessage> Buffered { get { lock (_gate) return _buffer?.ToArray() ?? []; } }

    public bool TrySend(IMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        lock (_gate)
        {
            if (_lifecycle.State.ForwardsMessages)
            {
                var remote = _remote ?? throw new InvalidOperationException("The moved game has no destination.");
                remote.Send(message);
                return true;
            }
            if (!_lifecycle.State.TransferPending || _buffer is null) return false;
            if (_uncertain is not null || _confirming || _recovering) throw new ServerOverloadedException("The game transfer is being committed.");
            if (_buffer.Count >= Available()) throw new ServerOverloadedException("No room to replay the transfer buffer.");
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
            if (!_lifecycle.State.CanBeginMove) throw new InvalidOperationException("The game is not running.");
            _buffer = buffer;
            _limit = limit;
            return _pause();
        }
    }
    public void Commit(IGameArrival arrival, IRemoteServer remote)
    {
        ArgumentNullException.ThrowIfNull(arrival);
        ArgumentNullException.ThrowIfNull(remote);
        Confirm(buffered =>
        {
            try { arrival.Commit(buffered); }
            catch (TransferOutcomeUnknownException)
            {
                lock (_gate) _uncertain = arrival;
                throw;
            }
            catch
            {
                lock (_gate) _uncertain = null;
                throw;
            }
            return Task.CompletedTask;
        }, () =>
        {
            _uncertain = null;
            _remote = remote;
            _lifecycle.MarkMoved();
        }, requireBuffer: true, retry: arrival).GetAwaiter().GetResult();
    }
    public Task Cancel() => Confirm(_resume, () =>
    {
        _lifecycle.Resume();
        _recovering = false;
    }, recovering: true);

    public void CompleteRelocation()
    {
        lock (_gate)
        {
            EnsureNotConfirming();
            if (_uncertain is not null || _recovering || !_lifecycle.State.TransferPending) throw new InvalidOperationException("No relocation in progress.");
            _buffer = null;
            _lifecycle.Resume();
        }
    }

    public void CompleteRelocation(Action<IReadOnlyCollection<IMessage>> activate)
    {
        ArgumentNullException.ThrowIfNull(activate);
        ConfirmRelocation(buffered =>
        {
            activate(buffered);
            return Task.CompletedTask;
        }, static () => { }).GetAwaiter().GetResult();
    }

    public Task ConfirmRelocation(Func<IReadOnlyCollection<IMessage>, Task> activate, Action adoptPlacement)
    {
        ArgumentNullException.ThrowIfNull(activate);
        ArgumentNullException.ThrowIfNull(adoptPlacement);
        return Confirm(activate, () =>
        {
            adoptPlacement();
            _lifecycle.Resume();
        });
    }

    private Task Confirm(Func<IReadOnlyCollection<IMessage>, Task> confirm, Action publish, bool requireBuffer = false, bool recovering = false, IGameArrival? retry = null)
    {
        IReadOnlyCollection<IMessage> buffered;
        lock (_gate)
        {
            EnsureNotConfirming();
            if (_uncertain is not null && !ReferenceEquals(retry, _uncertain))
                throw new InvalidOperationException("The original commit must be resolved first.");
            if ((_recovering && !recovering) || !_lifecycle.State.TransferPending || (requireBuffer && _buffer is null))
                throw new InvalidOperationException("The game has no active transfer.");
            buffered = _buffer?.ToArray() ?? [];
            _recovering = recovering;
            _confirming = true;
        }
        return FinishConfirmation(confirm, publish, buffered);
    }

    private async Task FinishConfirmation(Func<IReadOnlyCollection<IMessage>, Task> confirm,
        Action publish, IReadOnlyCollection<IMessage> buffered)
    {
        try
        {
            await confirm(buffered).ConfigureAwait(false);
            lock (_gate)
            {
                publish();
                _buffer = null;
                _confirming = false;
            }
        }
        catch
        {
            lock (_gate) _confirming = false;
            throw;
        }
    }

    private void EnsureNotConfirming()
    {
        if (_confirming) throw new InvalidOperationException("The game transfer is being committed.");
    }
}
