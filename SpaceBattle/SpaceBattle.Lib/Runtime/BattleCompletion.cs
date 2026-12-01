namespace SpaceBattle.Lib;

internal sealed class BattleCompletion(IBattleResultStore? results, IManagedGameRegistry games,
    SemaphoreSlim lifecycle, ILog log, Action<string>? releaseLobby) : IBattleCompletion
{
    private readonly IManagedGameRegistry _games = games ?? throw new ArgumentNullException(nameof(games));
    private readonly SemaphoreSlim _lifecycle = lifecycle ?? throw new ArgumentNullException(nameof(lifecycle));
    private readonly ILog _log = log ?? throw new ArgumentNullException(nameof(log));

    public void Schedule(IManagedGameHost host, BattleOutcome result)
    {
        if (results is null) return;
        var game = host.Game;
        _ = Task.Run(() => Archive(game, result));
    }

    private async Task Archive(IManagedGame game, BattleOutcome result)
    {
        await _lifecycle.WaitAsync().ConfigureAwait(false);
        try
        {
            var host = _games.Games.FirstOrDefault(host => host.Id == game.Id);
            if (host is not { State: GameHostState.Running } || !ReferenceEquals(host.Game, game)) return;
            results!.Save(game.Id, result);
            host.Game.Paused = true;
            host.MarkStopped();
            _games.Remove(game.Id);
            releaseLobby?.Invoke(game.Id);
        }
        catch (Exception error) { _log.Write(game.Id, error, ErrorAction.Skip, 0); }
        finally { _lifecycle.Release(); }
    }
}
