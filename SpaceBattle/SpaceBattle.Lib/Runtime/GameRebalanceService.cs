namespace SpaceBattle.Lib;

public sealed class GameRebalanceService(IServerThreads server, IManagedGameRegistry registry, SemaphoreSlim lifecycle,
    Func<string, IManagedGame> restore, Func<IManagedGame, ICommandTarget?, IManagedGameHost> hostFactory,
    Func<string, ICommandTarget> Route, Func<List<IMessage>> TransferBuffer, int TransferBufferLimit) : IGameRebalanceService
{
    private readonly IServerThreads _server = server ?? throw new ArgumentNullException(nameof(server));
    private readonly IManagedGameRegistry _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    private readonly SemaphoreSlim _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
    private readonly GameRelocation _relocation = new(
        restore ?? throw new ArgumentNullException(nameof(restore)),
        hostFactory ?? throw new ArgumentNullException(nameof(hostFactory)),
        Route ?? throw new ArgumentNullException(nameof(Route)),
        TransferBuffer ?? throw new ArgumentNullException(nameof(TransferBuffer)), TransferBufferLimit);

    public async Task<IServerThread> AddThread()
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            var hosts = ITransferGuard.RequireResolved(_registry.Games);
            var thread = _server.AddThread();
            await _relocation.RelocateAll(hosts).ConfigureAwait(false);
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

    public Task RebalanceCore() => _relocation.RelocateAll(ITransferGuard.RequireResolved(_registry.Games));
}
