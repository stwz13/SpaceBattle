using System.Text.Json;

namespace SpaceBattle.Lib;

internal static class SnapshotSets
{
    private const string Key = "SpaceBattle.ServerSnapshotSet";
    private const string Envelope = "#!spacebattle-snapshot-set 1\n";

    public static void Save(ISnapshotStore store, IReadOnlyDictionary<string, string> snapshots)
    {
        if (store is ISnapshotReplacementStore replacement)
            replacement.ReplaceAll(snapshots);
        else
            store.Save(Key, Envelope + JsonSerializer.Serialize(snapshots));
    }

    public static IEnumerable<string> Read(ISnapshotStore store, Func<IEnumerable<string>, IEnumerable<string>> select)
    {
        var ids = store.GameIds;
        if (ids.Contains(Key, StringComparer.Ordinal) &&
            store.Load(Key) is { } document && document.StartsWith(Envelope, StringComparison.Ordinal))
        {
            var snapshots = JsonSerializer.Deserialize<Dictionary<string, string>>(document[Envelope.Length..])
                ?? throw new FormatException("Invalid server snapshot set.");
            return select(snapshots.Keys).Select(id => snapshots[id]);
        }
        return select(ids).Select(store.Load);
    }
}
