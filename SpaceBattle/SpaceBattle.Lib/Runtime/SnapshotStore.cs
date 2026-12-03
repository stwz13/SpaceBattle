using System.Collections.Concurrent;

namespace SpaceBattle.Lib;

public interface ISnapshotStore
{
    IReadOnlyCollection<string> GameIds { get; }
    /// <summary>Atomically saves or replaces the value for one storage key.</summary>
    void Save(string gameId, string json);
    string Load(string gameId);
}

public sealed class MemorySnapshotStore(ConcurrentDictionary<string, string> snapshots) : ISnapshotReplacementStore
{
    private readonly ConcurrentDictionary<string, string> _snapshots = snapshots ?? throw new ArgumentNullException(nameof(snapshots));

    public IReadOnlyCollection<string> GameIds { get { lock (_snapshots) return _snapshots.Keys.ToArray(); } }
    public void Save(string gameId, string json) { lock (_snapshots) _snapshots[gameId] = json; }
    public string Load(string gameId) { lock (_snapshots) return _snapshots[gameId]; }

    public void ReplaceAll(IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        lock (_snapshots)
        {
            var replacement = values.ToArray();
            _snapshots.Clear();
            foreach (var (id, snapshot) in replacement) _snapshots[id] = snapshot;
        }
    }
}
