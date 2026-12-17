namespace SpaceBattle.Lib;

internal sealed class BattleContextAdapter(IGameWorldFactory worlds) : IBattleContextFactory
{
    public IBattleContext Create(string id) => Adapt(worlds.Create(id));

    public static IBattleContext Adapt(IGameWorld world) =>
        world as IBattleContext ?? new BattleContext(world.Id, world.Storage);
}
