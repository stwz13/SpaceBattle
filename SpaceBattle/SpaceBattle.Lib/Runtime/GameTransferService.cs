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
    private readonly RecoveryReservations<IMessage, IGameArrival> _arrivals = new(
        ArrivalFactory ?? throw new ArgumentNullException(nameof(ArrivalFactory)), Busy);
    private static ServerOverloadedException Busy() => new("The target is busy.");
    private readonly Func<IRemoteServer> _self = Self ?? throw new ArgumentNullException(nameof(Self));

    private readonly GameHandoff _handoff = new(registry, lifecycle, TransferBuffer, TransferBufferLimit);

    public void Send(IMessage message)
    {
        ArgumentNullException.ThrowIfNull(message);
        _registry.Find(message.GameId).Send(message);
    }

    public async Task Transfer(string id, IRemoteServer destination)
    {
        ArgumentNullException.ThrowIfNull(destination);
        if (ReferenceEquals(_self(), destination)) throw new ArgumentException("Source and destination must differ.");
        await _handoff.MoveAsync(id, destination).ConfigureAwait(false);
    }

    public async Task<IGameArrival> Receive(string snapshot)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(snapshot);
        if (!await _lifecycle.WaitAsync(0).ConfigureAwait(false)) throw Busy();
        try
        {
            if (!_server.IsRunning) throw new InvalidOperationException("Application is not running.");
            var game = _restore(snapshot);
            if (_registry.Contains(game.Id)) throw new TransferConflictException();
            game.Paused = true;
            return _arrivals.Prepare(game.Id, messages => Activate(game, messages));
        }
        finally { _lifecycle.Release(); }
    }

    private void Activate(IManagedGame game, IReadOnlyCollection<IMessage> messages)
    {
        if (!_lifecycle.Wait(0)) throw Busy();
        try
        {
            if (!_server.IsRunning) throw new InvalidOperationException("Application is not running.");
            // Topology and admission may have changed while the sender waited.
            if (_registry.Contains(game.Id)) throw new TransferConflictException();
            var host = _hostFactory(game, null);
            _registry.RegisterAfterActivation(game.Id, host, () => host.ActivateAsync(messages))
                .GetAwaiter().GetResult();
        }
        finally { _lifecycle.Release(); }
    }
}
