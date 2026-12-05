namespace SpaceBattle.Lib;

internal sealed class CollisionCandidateIndex
{
    private readonly CollisionPath[] _indexed;
    private readonly CollisionBounds[] _bounds;
    private readonly Grid _first;
    private readonly Grid _second;
    private readonly (long X, long Y) _padding;

    public CollisionCandidateIndex(CollisionPath[] indexed, CollisionPath[] queries, (long X, long Y) padding = default)
    {
        ArgumentNullException.ThrowIfNull(indexed);
        ArgumentNullException.ThrowIfNull(queries);
        _indexed = indexed;
        _bounds = indexed.Select(path => CollisionBounds.Swept(path.Segment)).ToArray();
        _padding = padding;
        var maximumDisplacement = indexed.Concat(queries).Select(path => path.MaximumDisplacement).DefaultIfEmpty().Max();
        var scale = Math.Max(1L, Math.Max(maximumDisplacement, Math.Max(padding.X, padding.Y)));
        _first = new Grid(2 * scale, 0);
        _second = new Grid(3 * scale, 3 * scale / 2);
        foreach (var (path, index) in indexed.Select((path, index) => (path, index)))
        {
            _first.Add(_bounds[index], index, path.Moves);
            _second.Add(_bounds[index], index, path.Moves);
        }
    }

    public IEnumerable<CollisionPath> Find(CollisionPath query)
    {
        var bounds = CollisionBounds.Swept(query.Segment).Expand(_padding);
        var movingOnly = !query.Moves;
        var candidates = _first.Find(bounds, movingOnly).ToHashSet();
        candidates.UnionWith(_second.Find(bounds, movingOnly));

        // Cell order depends on the geometry. Collision effects and ties use the original item order.
        foreach (var index in candidates.Order())
        {
            if (bounds.Overlaps(_bounds[index]))
                yield return _indexed[index];
        }
    }

    private sealed class Grid(long size, long origin)
    {
        private readonly Dictionary<(long X, long Y), Cell> _cells = new();

        public void Add(CollisionBounds bounds, int index, bool moves)
        {
            foreach (var key in Keys(bounds))
            {
                if (!_cells.TryGetValue(key, out var cell))
                {
                    cell = new Cell();
                    _cells.Add(key, cell);
                }
                cell.All.Add(index);
                if (moves) cell.Moving.Add(index);
            }
        }

        public IEnumerable<int> Find(CollisionBounds bounds, bool movingOnly)
        {
            foreach (var key in Keys(bounds))
            {
                if (!_cells.TryGetValue(key, out var cell)) continue;
                foreach (var index in movingOnly ? cell.Moving : cell.All)
                    yield return index;
            }
        }

        private IEnumerable<(long X, long Y)> Keys(CollisionBounds bounds)
        {
            var minX = CellIndex(bounds.MinX);
            var minY = CellIndex(bounds.MinY);
            var columns = checked((int)(CellIndex(bounds.MaxX) - minX + 1));
            var rows = checked((int)(CellIndex(bounds.MaxY) - minY + 1));
            foreach (var column in Enumerable.Range(0, columns))
            {
                foreach (var row in Enumerable.Range(0, rows))
                    yield return (minX + column, minY + row);
            }
        }

        private long CellIndex(long coordinate)
        {
            var (quotient, remainder) = Math.DivRem(coordinate - origin, size);
            return remainder < 0 ? quotient - 1 : quotient;
        }

        private sealed class Cell
        {
            public List<int> All { get; } = [];
            public List<int> Moving { get; } = [];
        }
    }
}
