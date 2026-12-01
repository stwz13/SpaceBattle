using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class FailingNamedTick(Action prepare) : IBattleTickRule
{
    public void Prepare(IReadOnlyCollection<IGameItem> items, TimeSpan elapsed) => prepare();
    public void Collide(WorldCollisionFrame frame) { }
    public void Complete(IReadOnlyCollection<IGameItem> items) { }
}
