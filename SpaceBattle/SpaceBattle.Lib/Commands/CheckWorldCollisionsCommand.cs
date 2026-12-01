namespace SpaceBattle.Lib;

internal sealed class CheckWorldCollisionsCommand(
    WorldCollisionFrame frame,
    Func<IGameItem, bool> isTarget,
    Func<IGameItem, bool> isSource,
    Func<IGameItem, IGameItem, Func<Vector>, ICommand> createCollision) : ICommand
{
    public void Execute()
    {
        var active = frame.Items.Distinct<IGameItem>(ReferenceEqualityComparer.Instance)
            .Where(item => !BattleItemProperties.IsDestroyed(item)).ToArray();
        var targets = active.Where(isTarget).Select(item => (Item: item, Segment: frame.PathFor(item))).ToArray();
        var sources = active.Where(isSource).Select(item => (Item: item, Segment: frame.PathFor(item))).ToArray();

        foreach (var target in targets)
        {
            foreach (var source in sources)
            {
                if (ReferenceEquals(target.Item, source.Item) ||
                    BattleItemProperties.IsDestroyed(target.Item) || BattleItemProperties.IsDestroyed(source.Item))
                {
                    continue;
                }

                createCollision(target.Item, source.Item, () => CollisionOffset.Between(target.Segment, source.Segment))
                    .Execute();
            }
        }
    }

}
