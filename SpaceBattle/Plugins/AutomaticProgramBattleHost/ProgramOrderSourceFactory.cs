using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class ProgramOrderSourceFactory : IOrderSourceFactory
{
    public IOrderSource Create(string gameId, IProgramOrderFlow programs)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(gameId);
        ArgumentNullException.ThrowIfNull(programs);
        return new ProgramOrderSource(programs.ReadOrder);
    }
}
