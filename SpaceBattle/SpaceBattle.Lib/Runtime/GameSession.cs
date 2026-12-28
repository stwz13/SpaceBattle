namespace SpaceBattle.Lib;

public sealed class GameSession(IGameRuntime runtime, ISnapshotStore store, BattleOptions options) : IGameSession
{
    private readonly SnapshotOptions _snapshots = (options ?? throw new ArgumentNullException(nameof(options))).Snapshots;
    private readonly string[] _games = options.World.Games;
    private readonly object _gate = new();
    private Task? _stopping;
    internal IGameIdAdmission? GameIds { get; init; }
    public string? Denial(string gameId) => GameIds?.Denial(gameId);
    public IGameRuntime Runtime { get; } = runtime ?? throw new ArgumentNullException(nameof(runtime));
    public ISnapshotStore Store { get; } = store ?? throw new ArgumentNullException(nameof(store));
    public async Task Start()
    {
        Runtime.Server.Start();
        try
        {
            if (_snapshots.RestoreOnStart) await Runtime.Restore(Store).ConfigureAwait(false);
            foreach (var id in _games.Where(id => GameIds?.Denial(id) is null && !Runtime.Games.Any(game => game.Id == id)).ToArray())
                Runtime.Start(id);
        }
        catch
        {
            await Runtime.Server.SoftStop().ConfigureAwait(false);
            throw;
        }
    }
    public Task Stop() { lock (_gate) return _stopping ??= StopCore(); }
    private async Task StopCore()
    {
        if (!Runtime.Server.IsRunning) return;
        if (_snapshots.SnapshotOnStop) await Runtime.SnapshotAndStop(Store).ConfigureAwait(false);
        else await Runtime.Server.SoftStop().ConfigureAwait(false);
    }
}
