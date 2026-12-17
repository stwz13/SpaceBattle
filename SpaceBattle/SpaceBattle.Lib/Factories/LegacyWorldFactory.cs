namespace SpaceBattle.Lib;

internal sealed class LegacyWorldFactory(IBattleContextFactory factory) : IGameWorldFactory
{
    public IGameWorld Create(string id) => factory.Create(id);
}
