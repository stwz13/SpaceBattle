using SpaceBattle.Lib;

namespace SpaceBattle.Examples;

internal sealed class MultiStepMovementBatch : IMovementBatch
{
    private static readonly IEqualityComparer<IGameItem> Identity = ReferenceEqualityComparer.Instance;
    private readonly Dictionary<IGameItem, List<MovementSegment>> _paths = new(Identity);

    public bool HasPath(IGameItem item) => _paths.ContainsKey(item);
    public bool CanRecord(IGameItem item) => true;

    public void Record(IGameItem item, MovementSegment segment, ITransactionUndo? undo)
    {
        if (!_paths.TryGetValue(item, out var path))
            _paths.Add(item, path = []);
        path.Add(segment);
        undo?.Record(() =>
        {
            path.RemoveAt(path.Count - 1);
            if (path.Count == 0)
                _paths.Remove(item);
        });
    }

    public IEnumerable<(IGameItem Item, MovementSegment Segment)> Pending =>
        _paths.SelectMany(entry => entry.Value.Select(segment => (entry.Key, segment)));

    public IEnumerable<WorldCollisionFrame> CreateFrames(IReadOnlyCollection<IGameItem> items)
    {
        var substeps = _paths.Values.Select(path => path.Count).DefaultIfEmpty(1).Max();
        foreach (var index in Enumerable.Range(0, substeps))
        {
            var positions = _paths.ToDictionary(entry => entry.Key,
                entry => index < entry.Value.Count ? entry.Value[index] : entry.Value[^1].AtEnd(),
                Identity);
            yield return new WorldCollisionFrame(items, positions);
        }
    }
}
