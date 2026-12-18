namespace Adapters.Execution;

public sealed record NodeLoad(string Node, int Queued, double Busy, double MigrationCost);

public sealed class Placement
{
    private readonly SemaphoreSlim _slots;
    private readonly double _margin;
    public Placement(int parallelMoves, double margin)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(parallelMoves);
        if (!double.IsFinite(margin) || margin < 0) throw new ArgumentOutOfRangeException(nameof(margin));
        _slots = new SemaphoreSlim(parallelMoves, parallelMoves);
        _margin = margin;
    }

    public async Task<bool> Rebalance(NodeLoad source, IEnumerable<NodeLoad> candidates, Func<string, Task> move)
    {
        var target = candidates.Where(node => node.Node != source.Node)
            .MinBy(node => node.Queued + node.Busy + node.MigrationCost);
        if (target == null || source.Queued + source.Busy <= target.Queued + target.Busy + target.MigrationCost + _margin)
            return false;
        if (!await _slots.WaitAsync(0)) return false;
        try
        {
            await move(target.Node);
            return true;
        }
        finally { _slots.Release(); }
    }
}
