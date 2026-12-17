namespace SpaceBattle.Lib;

public sealed class ServerApplication(IGameRuntime runtime, IPlayerTokenValidator tokens,
    Func<PlayerIdentity, IMessageReceiver> receiver, ISnapshotStore store, ServerOptions options, object gate) : IServerApplication, IGameIdAdmission
{
    private readonly Func<PlayerIdentity, IMessageReceiver> _receiver = receiver ?? throw new ArgumentNullException(nameof(receiver));
    private readonly SnapshotOptions _snapshots = (options ?? throw new ArgumentNullException(nameof(options))).Snapshots;
    private readonly string[] _games = options.World.Games;
    private readonly object _gate = gate ?? throw new ArgumentNullException(nameof(gate));
    private Task? _stopping;
    internal IGameIdAdmission? GameIds { get; init; }
    public string? Denial(string gameId) => GameIds?.Denial(gameId);
    public IGameRuntime Runtime { get; } = runtime ?? throw new ArgumentNullException(nameof(runtime));
    public IPlayerTokenValidator Tokens { get; } = tokens ?? throw new ArgumentNullException(nameof(tokens));
    public ISnapshotStore Store { get; } = store ?? throw new ArgumentNullException(nameof(store));
    public IMessageReceiver Receiver(PlayerIdentity player) => _receiver(player);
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
