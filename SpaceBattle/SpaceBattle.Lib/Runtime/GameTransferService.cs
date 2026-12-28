namespace SpaceBattle.Lib;

public sealed class GameTransferService(IServerAvailability server, IManagedGameRegistry registry,
    SemaphoreSlim lifecycle, Func<string, IManagedGame> restore,
    Func<IManagedGame, ICommandTarget?, IManagedGameHost> hostFactory, Func<List<IMessage>> TransferBuffer,
    Func<Action<IReadOnlyCollection<IMessage>>, Action, IGameArrival> ArrivalFactory, int TransferBufferLimit,
    Func<IRemoteServer> Self)
    : IGameTransferService
{
    private readonly IServerAvailability _server = server ?? throw new ArgumentNullException(nameof(server));
    private readonly IManagedGameRegistry _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    private readonly SemaphoreSlim _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
    private readonly Func<string, IManagedGame> _restore = restore ?? throw new ArgumentNullException(nameof(restore));
    private readonly Func<IManagedGame, ICommandTarget?, IManagedGameHost> _hostFactory =
        hostFactory ?? throw new ArgumentNullException(nameof(hostFactory));
    private readonly Func<List<IMessage>> _transferBuffer = TransferBuffer ?? throw new ArgumentNullException(nameof(TransferBuffer));
    private readonly Func<Action<IReadOnlyCollection<IMessage>>, Action, IGameArrival> _arrivalFactory =
        ArrivalFactory ?? throw new ArgumentNullException(nameof(ArrivalFactory));
    private readonly Func<IRemoteServer> _self = Self ?? throw new ArgumentNullException(nameof(Self));

    // Only accessed under the topology semaphore. Keep the original peer session across HTTP retries.
    private readonly Dictionary<string, (IManagedGameHost Host, IGameArrival Arrival, IRemoteServer Peer)> _pending = new(StringComparer.Ordinal);

    public void Send(IMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        _registry.Find(message.GameId).Send(message);
    }

    public async Task Transfer(string id, IRemoteServer destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (ReferenceEquals(_self(), destination)) throw new ArgumentException("Source and destination must differ.");
        // A server accepts only one topology operation at a time. Reject instead of deadlocking crossed transfers.
        if (!await _lifecycle.WaitAsync(0).ConfigureAwait(false)) throw new ServerOverloadedException("Server management is in progress.");
        IManagedGameHost? source = null;
        IGameArrival? arrival = null;
        try
        {
            if (TakePendingTransfer(id, destination) is { } pending)
            {
                source = pending.Host;
                arrival = pending.Arrival;
            }
            else
            {
                source = _registry.FindManaged(id);
                var snapshot = await source.BeginTransfer(_transferBuffer(), TransferBufferLimit).ConfigureAwait(false);
                arrival = await destination.Receive(snapshot).ConfigureAwait(false);
            }
            source.CommitTransfer(arrival, destination);
        }
        catch (TransferOutcomeUnknownException) when (source is not null && arrival is not null)
        {
            _pending[id] = (source, arrival, destination);
            throw;
        }
        catch (Exception transferError)
        {
            try
            {
                if (arrival?.IsCommitted != true) await RollBack(arrival, source).ConfigureAwait(false);
                else if (source is not null) source.CommitTransfer(arrival, destination);
            }
            catch (Exception recoveryError)
            {
                throw new AggregateException("Game transfer recovery failed.", transferError, recoveryError);
            }
            throw;
        }
        finally { _lifecycle.Release(); }
    }

    private (IManagedGameHost Host, IGameArrival Arrival)? TakePendingTransfer(string id, IRemoteServer destination)
    {
        if (!_pending.TryGetValue(id, out var pending)) return null;
        if (!ReferenceEquals(destination, pending.Peer)) throw new TransferConflictException();
        _pending.Remove(id);
        return (pending.Host, pending.Arrival);
    }

    private static async Task RollBack(IGameArrival? arrival, IManagedGameHost? source)
    {
        try { arrival?.Abort(); }
        finally
        {
            if (source?.State == GameHostState.Moving) await source.CancelTransfer().ConfigureAwait(false);
        }
    }

    public async Task<IGameArrival> Receive(string snapshot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshot);
        if (!await _lifecycle.WaitAsync(0).ConfigureAwait(false)) throw new ServerOverloadedException("The target is busy.");
        try
        {
            _server.EnsureRunning();
            var game = _restore(snapshot);
            if (_registry.Contains(game.Id)) throw new TransferConflictException();
            game.Paused = true;
            var host = _hostFactory(game, null);
            return _arrivalFactory(messages =>
            {
                _registry.RegisterAfterActivation(game.Id, host, () => host.ActivateAsync(messages))
                    .GetAwaiter().GetResult();
                _lifecycle.Release();
            }, () => _lifecycle.Release());
        }
        catch { _lifecycle.Release(); throw; }
    }
}
