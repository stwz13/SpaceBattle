namespace SpaceBattle.Lib;

public sealed class ThreadRemovalService(IServerThreadRemoval server, IGameRebalanceService rebalancing,
    SemaphoreSlim lifecycle) : IThreadRemoval
{
    private readonly IServerThreadRemoval _server = server ?? throw new ArgumentNullException(nameof(server));
    private readonly IGameRebalanceService _rebalancing = rebalancing ?? throw new ArgumentNullException(nameof(rebalancing));
    private readonly SemaphoreSlim _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));

    public async Task RemoveThread(string id)
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try { await _server.RemoveThread(id, _ => _rebalancing.RebalanceCore()).ConfigureAwait(false); }
        finally { _lifecycle.Release(); }
    }
}
