using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class BattleOutcomeQuery(IBattleResultReader? archive, IActiveBattleResultReader active) : IHttpBattleResultQuery
{
    public async Task<IResult> Read(IGameCatalogView games, string gameId)
    {
        if (archive?.Find(gameId) is { } archived) return Results.Ok(archived);
        if (games.Games.FirstOrDefault(game => game.Id == gameId) is not { } host)
            return archive?.Find(gameId) is { } saved ? Results.Ok(saved) : Results.NotFound();
        var result = await active.ReadOutcome(host);
        return result is null ? Results.NotFound() : Results.Ok(result);
    }
}
