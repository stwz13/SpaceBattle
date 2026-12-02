using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public interface IHttpBattleResultReader { Task<IResult> Read(IGameCatalogView games, string gameId); }
