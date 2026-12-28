namespace SpaceBattle.Lib;

public sealed class GameSnapshotService(IExecutionLifetime server, IManagedGameRegistry registry, SemaphoreSlim lifecycle,
    Func<string, IManagedGame> restore, IGameStarter starter) : IBattleSnapshots
{
    private readonly IServerLifecycle _serverLifecycle = server ?? throw new ArgumentNullException(nameof(server));
    private readonly IServerAvailability _serverAvailability = server;
    private readonly IManagedGameRegistry _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    private readonly SemaphoreSlim _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
    private readonly Func<string, IManagedGame> _restore = restore ?? throw new ArgumentNullException(nameof(restore));
    private readonly IGameStarter _starter = starter ?? throw new ArgumentNullException(nameof(starter));

    public async Task<IReadOnlyDictionary<string, string>> SnapshotAndStop(ISnapshotStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            var games = ITransferGuard.RequireResolved(_registry.Games).Where(game => game.State == GameHostState.Running).ToArray();
            return await SaveAndStop(store, games).ConfigureAwait(false);
        }
        finally { _lifecycle.Release(); }
    }

    private async Task<IReadOnlyDictionary<string, string>> SaveAndStop(ISnapshotStore store, IManagedGameHost[] games)
    {
        try
        {
            var snapshots = await Task.WhenAll(games.Select(async game =>
                await game.PauseAndSnapshot().ConfigureAwait(false))).ConfigureAwait(false);
            var result = games.Select((game, index) => KeyValuePair.Create(game.Id, snapshots[index])).ToDictionary();
            SnapshotSets.Save(store, result);
            await _serverLifecycle.SoftStop().ConfigureAwait(false);
            Array.ForEach(games, game => game.MarkStopped());
            return result;
        }
        catch
        {
            if (_serverAvailability.IsRunning)
                await Task.WhenAll(games.Where(game => game.State == GameHostState.Moving).Select(async game =>
                    await game.Resume().ConfigureAwait(false))).ConfigureAwait(false);
            throw;
        }
    }

    internal Func<IEnumerable<string>, IEnumerable<string>> SelectGameIds { get; set; } = ids => ids;

    public async Task Restore(ISnapshotStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            var games = SnapshotSets.Read(store, SelectGameIds).Select(_restore).ToArray();
            if (games.Select(game => game.Id).Distinct().Count() != games.Length || games.Any(game => _registry.Contains(game.Id)))
                throw new ArgumentException("The snapshot contains an existing game.");
            var starts = games.Select(async game =>
                await _starter.StartCoreAsync(game).ConfigureAwait(false)).ToArray();
            try { await Task.WhenAll(starts).ConfigureAwait(false); }
            catch (Exception failure)
            {
                var rollback = Task.WhenAll(starts.Select((start, index) =>
                    UndoStart(games[index], start)));
                try { await rollback.ConfigureAwait(false); }
                catch (Exception cleanup)
                {
                    throw new AggregateException("Restore and cleanup failed.", failure, rollback.Exception ?? cleanup);
                }
                throw;
            }
        }
        finally { _lifecycle.Release(); }
    }

    private async Task UndoStart(IManagedGame game, Task<IManagedGameHost> start)
    {
        if (!start.IsCompletedSuccessfully) return;
        var host = await start.ConfigureAwait(false);
        if (!_registry.Contains(game.Id) || !ReferenceEquals(_registry.FindManaged(game.Id), host)) return;
        host.MarkStopped();
        try
        {
            await host.Execute(() =>
            {
                game.Paused = true;
                host.Activation.Suspend();
            }).ConfigureAwait(false);
            if (host.Activation is IGameSuspensionCleanup cleanup)
                await cleanup.SuspensionCleanup.ConfigureAwait(false);
        }
        finally { _registry.Remove(game.Id); }
    }
}
