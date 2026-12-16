using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public interface IGameStartBinding
{
    void Bind(Action<IConfirmedGameStart, string, long> start);
}
