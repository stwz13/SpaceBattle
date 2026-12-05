namespace SpaceBattle.Lib;

internal sealed class CheckWorldCollisionsCommand(
    WorldCollisionFrame frame,
    Func<IGameItem, bool> isTarget,
    Func<IGameItem, bool> isSource,
    Func<IGameItem, IGameItem, Func<Vector>, ICommand> createCollision,
    (long X, long Y)? sweepPadding) : ICommand
{
    public void Execute()
    {
        var active = frame.Items.Distinct<IGameItem>(ReferenceEqualityComparer.Instance)
            .Where(item => !BattleItemProperties.IsDestroyed(item)).ToArray();
        var targets = active.Where(isTarget).Select(item => new CollisionPath(item, frame.PathFor(item))).ToArray();
        var sources = active.Where(isSource).Select(item => new CollisionPath(item, frame.PathFor(item))).ToArray();

        if (!targets.Any(path => path.Moves) && !sources.Any(path => path.Moves))
            return;

        var index = sweepPadding is { } padding ? new CollisionCandidateIndex(sources, targets, padding) : null;
        foreach (var target in targets)
        {
            foreach (var source in index?.Find(target) ?? sources.Where(source => target.Moves || source.Moves))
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
