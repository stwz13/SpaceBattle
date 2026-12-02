namespace SpaceBattle.Lib;

public sealed class BattleObservationReader(IGameCatalogView games, IBattleResultReader? archive, Func<BattleObservation> project)
    : IBattleObservationReader
{
    private readonly IGameCatalogView _games = games ?? throw new ArgumentNullException(nameof(games));
    private readonly Func<BattleObservation> _project = project ?? throw new ArgumentNullException(nameof(project));

    public async Task<BattleObservation?> Read(string gameId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var host = _games.Games.FirstOrDefault(game => game.Id == gameId);
        if (host is null) return ReadArchive(gameId);
        if (host.State != GameHostState.Running) return ReadArchive(gameId) ?? throw Unavailable();

        BattleObservation? observation = null;
        var game = host.Game;
        await host.Execute(() =>
        {
            if (host.State == GameHostState.Running && ReferenceEquals(host.Game, game)) observation = _project();
        }).WaitAsync(cancellationToken).ConfigureAwait(false);
        return observation ?? ReadArchive(gameId) ?? throw Unavailable();
    }

    private BattleObservation? ReadArchive(string id) => archive?.Find(id) is { } result ? new(result, [], Archived: true) : null;
    private static Exception Unavailable() => new ServerOverloadedException("The battle is temporarily unavailable.");
}
