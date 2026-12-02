using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public interface IHttpBattleResultQuery
{
    Task<IResult> Read(IGameCatalogView games, string gameId);
}
