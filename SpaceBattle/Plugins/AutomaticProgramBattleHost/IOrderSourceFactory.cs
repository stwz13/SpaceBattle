using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public interface IOrderSourceFactory
{
    IOrderSource Create(string gameId, IProgramOrderFlow programs);
}
