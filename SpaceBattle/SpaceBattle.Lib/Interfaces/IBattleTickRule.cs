namespace SpaceBattle.Lib;

public interface IBattleTickRule
{
    void Prepare(IReadOnlyCollection<IGameItem> items, TimeSpan elapsed);
    void Collide(WorldCollisionFrame frame);
    void Complete(IReadOnlyCollection<IGameItem> items);
}
