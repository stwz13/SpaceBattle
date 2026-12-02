namespace SpaceBattle.Lib;

public sealed class GameLifecycle(IServerAvailability server, IManagedGameRegistry games, SemaphoreSlim lifecycle,
    Func<string, IManagedGame> create, Func<IManagedGame, IServerThread?, IManagedGameHost> hostFactory)
    : IGameLifecycle, IGameStarter
{
    private readonly IServerAvailability _server = server ?? throw new ArgumentNullException(nameof(server));
    private readonly IManagedGameRegistry _games = games ?? throw new ArgumentNullException(nameof(games));
    private readonly SemaphoreSlim _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
    private readonly Func<string, IManagedGame> _create = create ?? throw new ArgumentNullException(nameof(create));
    private readonly Func<IManagedGame, IServerThread?, IManagedGameHost> _hostFactory =
        hostFactory ?? throw new ArgumentNullException(nameof(hostFactory));

    public IManagedGameHost Start(string id) => Start(_create(id));

    public IManagedGameHost Start(IManagedGame game)
    {
        if (!_lifecycle.Wait(0)) throw new ServerOverloadedException("Server management is in progress.");
        try { return StartCore(game); }
        finally { _lifecycle.Release(); }
    }

    public IManagedGameHost StartCore(IManagedGame game) => StartCoreAsync(game).GetAwaiter().GetResult();

    public async Task<IManagedGameHost> StartCoreAsync(IManagedGame game)
    {
        ArgumentNullException.ThrowIfNull(game);
        _server.EnsureRunning();
        var host = _hostFactory(game, null);
        _games.Add(game.Id, host);
        try
        {
            game.Paused = true;
            await host.Wake().ConfigureAwait(false);
            return host;
        }
        catch
        {
            _games.Remove(game.Id);
            throw;
        }
    }
}
