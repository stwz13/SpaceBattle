using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

/// <summary>Used only on the owning game thread. The namespace is stable across snapshots.</summary>
public sealed class GameObjectIds : IGameObjectIds
{
    private readonly ulong _space;
    private readonly IGameItemStorage _storage;
    private readonly Func<ITransactionUndo?> _undo;
    private long _position;

    public GameObjectIds(ulong space, IGameItemStorage storage, Func<ITransactionUndo?> undo)
    {
        ArgumentNullException.ThrowIfNull(storage);
        ArgumentNullException.ThrowIfNull(undo);
        _space = space;
        _storage = storage;
        _undo = undo;
    }

    public string Next()
    {
        var before = _position;
        var occupied = _storage.GetSnapshot().Select(item => item.GetProperty(SerializationDependencies.IdProperty))
            .OfType<string>().ToHashSet(StringComparer.Ordinal);
        var next = Enumerable.Range(1, checked(occupied.Count + 1)).Select(offset => checked(before + offset))
            .First(number => !occupied.Contains(Format(number)));
        _undo()?.Record(() =>
        {
            if (_position == next) _position = before;
        });
        _position = next;
        return Format(next);
    }

    private string Format(long number) => $"{_space:x16}{number:x16}";

    public JsonNode Save() => new JsonObject { ["version"] = 1, ["position"] = _position };

    public void Restore(JsonNode node)
    {
        if (node is not JsonObject saved || saved["version"] is not JsonValue version ||
            !version.TryGetValue<int>(out var v) || v != 1 || saved["position"] is not JsonValue position ||
            !position.TryGetValue<long>(out var value) || value < 0)
            throw new FormatException("Invalid object ID sequence.");
        _position = value;
    }
}
