using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class BattleOutcomeQuery(IBattleResultReader? archive) : IHttpBattleResultReader
{
    public async Task<IResult> Read(IGameCatalogView games, string gameId)
    {
        if (archive?.Find(gameId) is { } archived) return Results.Ok(archived);
        if (games.Games.FirstOrDefault(game => game.Id == gameId) is not { } host)
            return archive?.Find(gameId) is { } saved ? Results.Ok(saved) : Results.NotFound();
        BattleOutcome? result = null;
        await host.Execute(() => result = BattleSimulationModule.ReadOutcome());
        return result is null ? Results.NotFound() : Results.Ok(result);
    }
}
