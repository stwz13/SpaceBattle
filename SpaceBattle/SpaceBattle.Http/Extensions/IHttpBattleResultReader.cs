using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public interface IHttpBattleResultReader { Task<IResult> Read(IGameRuntime runtime, string gameId); }
