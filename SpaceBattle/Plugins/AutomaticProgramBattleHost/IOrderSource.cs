using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public interface IOrderSource
{
    Task<ProgramOrder?> Read(PlayerIdentity player, CancellationToken token);
}
