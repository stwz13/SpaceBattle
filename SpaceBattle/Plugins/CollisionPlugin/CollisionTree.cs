namespace SpaceBattle.Lib;

public class CollisionTree : ICollisionIndex
{
    private readonly IReadOnlyDictionary<int, CollisionTree> _children;
    private readonly bool _terminal;

    public CollisionTree(IEnumerable<IEnumerable<int>> paths)
        : this(paths.Select(path => path.ToArray()).ToList(), calculatePadding: true)
    {
    }

    private CollisionTree(IReadOnlyList<int[]> paths, bool calculatePadding = false)
    {
        if (calculatePadding)
            SweepPadding = CalculateSweepPadding(paths);
        _terminal = paths.Any(path => path.Length == 0);
        _children = paths
            .Where(path => path.Length > 0)
            .GroupBy(path => path[0])
            .ToDictionary(
                group => group.Key,
                group => new CollisionTree(group.Select(path => path[1..]).ToList()));
    }

    internal (long X, long Y) SweepPadding { get; }

    private static (long X, long Y) CalculateSweepPadding(IEnumerable<int[]> paths)
    {
        long x = 0, y = 0;
        foreach (var path in paths.Where(path => path.Length == CollisionFile.VectorLength))
        {
            x = Math.Max(x, MinimumSeparation(path[0], path[2]));
            y = Math.Max(y, MinimumSeparation(path[1], path[3]));
        }
        return (x, y);
    }

    // The gap between two swept intervals cannot exceed their minimum same-time separation.
    private static long MinimumSeparation(int offset, int relativeDisplacement)
    {
        var end = (long)offset + relativeDisplacement;
        return Math.Sign(offset) == Math.Sign(end) ? Math.Min(Math.Abs((long)offset), Math.Abs(end)) : 0;
    }

    public bool Contains(IEnumerable<int> path) => Walk(path.ToArray());

    private bool Walk(ReadOnlySpan<int> path) => path.IsEmpty
        ? _terminal
        : _children.TryGetValue(path[0], out var child) && child.Walk(path[1..]);
}
