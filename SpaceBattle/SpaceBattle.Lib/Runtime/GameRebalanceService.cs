namespace SpaceBattle.Lib;

public sealed class GameRebalanceService(IServerThreads server, IManagedGameRegistry registry, SemaphoreSlim lifecycle,
    Func<string, IManagedGame> restore, Func<IManagedGame, ICommandTarget?, IManagedGameHost> hostFactory,
    Func<string, ICommandTarget> Route, Func<List<IMessage>> TransferBuffer, int TransferBufferLimit) : IGameRebalanceService
{
    private readonly IServerThreads _server = server ?? throw new ArgumentNullException(nameof(server));
    private readonly IManagedGameRegistry _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    private readonly SemaphoreSlim _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
    private readonly Func<string, IManagedGame> _restore = restore ?? throw new ArgumentNullException(nameof(restore));
    private readonly Func<IManagedGame, ICommandTarget?, IManagedGameHost> _hostFactory =
        hostFactory ?? throw new ArgumentNullException(nameof(hostFactory));
    private readonly Func<string, ICommandTarget> _route = Route ?? throw new ArgumentNullException(nameof(Route));
    private readonly Func<List<IMessage>> _transferBuffer = TransferBuffer ?? throw new ArgumentNullException(nameof(TransferBuffer));

    public async Task<IServerThread> AddThread()
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            var hosts = ITransferGuard.RequireResolved(_registry.Games);
            var thread = _server.AddThread();
            await RelocateAll(hosts).ConfigureAwait(false);
            return thread;
        }
        finally { _lifecycle.Release(); }
    }

    public async Task Rebalance()
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try { await RebalanceCore().ConfigureAwait(false); }
        finally { _lifecycle.Release(); }
    }

    public Task RebalanceCore() => RelocateAll(ITransferGuard.RequireResolved(_registry.Games));

    private Task RelocateAll(IEnumerable<IManagedGameHost> hosts) =>
        Task.WhenAll(hosts
            .Where(host => host.State == GameHostState.Running)
            .Select(host => (Host: host, Target: _route(host.Id)))
            .Where(pair => !ReferenceEquals(pair.Host.Thread, pair.Target))
            .Select(pair => Relocate(pair.Host, pair.Target)));

    private async Task Relocate(IManagedGameHost host, ICommandTarget target)
    {
        try
        {
            var snapshot = await host.BeginTransfer(_transferBuffer(), TransferBufferLimit).ConfigureAwait(false);
            var game = _restore(snapshot);
            game.Paused = true;
            await host.RelocateAsync(_hostFactory(game, target)).ConfigureAwait(false);
        }
        catch
        {
            if (host.State == GameHostState.Moving) await host.CancelTransfer().ConfigureAwait(false);
            throw;
        }
    }
}
