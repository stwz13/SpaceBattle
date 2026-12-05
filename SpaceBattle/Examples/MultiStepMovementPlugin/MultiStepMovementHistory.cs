using System.Text.Json;
using System.Text.Json.Nodes;
using SpaceBattle.Lib;

namespace SpaceBattle.Examples;

internal sealed class MultiStepMovementHistory
{
    private static readonly IEqualityComparer<IGameItem> Identity = ReferenceEqualityComparer.Instance;
    private Dictionary<IGameItem, List<MovementSegment>> _paths = new(Identity);

    public bool HasPath(IGameItem item) => _paths.ContainsKey(item);

    public void Record(IGameItem item, MovementSegment segment, ITransactionUndo? undo)
    {
        var paths = _paths;
        if (!paths.TryGetValue(item, out var path))
            paths.Add(item, path = []);
        path.Add(segment);
        undo?.Record(() =>
        {
            path.RemoveAt(path.Count - 1);
            if (path.Count == 0)
                paths.Remove(item);
        });
    }

    public JsonNode? Save()
    {
        if (_paths.Count == 0) return null;
        return JsonSerializer.SerializeToNode(_paths.SelectMany(entry => entry.Value.Select(segment =>
            new SavedPath((string)entry.Key.GetProperty(SerializationDependencies.IdProperty),
                segment.StartX, segment.StartY, segment.EndX, segment.EndY))).ToArray());
    }

    public void Restore(JsonNode state, IGameItemStorage storage)
    {
        var paths = state.Deserialize<SavedPath[]>() ?? throw new FormatException("Expected multi-step movement paths.");
        var items = storage.GetSnapshot().ToDictionary(item => (string)item.GetProperty(SerializationDependencies.IdProperty),
            StringComparer.Ordinal);
        foreach (var path in paths)
        {
            if (items.TryGetValue(path.ItemId, out var item))
                Record(item, new MovementSegment(new Vector(path.StartX, path.StartY), new Vector(path.EndX, path.EndY)), null);
        }
    }

    public IEnumerable<WorldCollisionFrame> TakeFrames(IReadOnlyCollection<IGameItem> items)
    {
        var paths = _paths;
        _paths = new Dictionary<IGameItem, List<MovementSegment>>(Identity);
        return CreateFrames(items, paths);
    }

    private static IEnumerable<WorldCollisionFrame> CreateFrames(IReadOnlyCollection<IGameItem> items,
        Dictionary<IGameItem, List<MovementSegment>> paths)
    {
        var substeps = paths.Values.Select(path => path.Count).DefaultIfEmpty(1).Max();
        foreach (var index in Enumerable.Range(0, substeps))
        {
            var positions = paths.ToDictionary(entry => entry.Key,
                entry => index < entry.Value.Count ? entry.Value[index] : entry.Value[^1].AtEnd(),
                Identity);
            yield return new WorldCollisionFrame(items, positions);
        }
    }

    private sealed record SavedPath(string ItemId, int StartX, int StartY, int EndX, int EndY);
}
