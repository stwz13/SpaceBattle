namespace SpaceBattle.Lib;

public interface ISnapshotBatchStore : ISnapshotReplacementStore
{
    void SaveAll(IReadOnlyDictionary<string, string> snapshots);
    void ISnapshotReplacementStore.ReplaceAll(IReadOnlyDictionary<string, string> snapshots) => SaveAll(snapshots);
}

/// <summary>One atomic file replacement publishes the complete server snapshot, removing stale games.</summary>
public sealed class FileSnapshotStore : ISnapshotBatchStore
{
    private readonly string _path;
    private readonly object _gate;
    private readonly ISnapshotSetFormat _format;

    public FileSnapshotStore(string path, object gate) : this(path, gate, new JsonSnapshotSetFormat()) { }

    public FileSnapshotStore(string path, object gate, ISnapshotSetFormat format)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        _path = path;
        _gate = gate ?? throw new ArgumentNullException(nameof(gate));
        _format = format ?? throw new ArgumentNullException(nameof(format));
    }

    public IReadOnlyCollection<string> GameIds { get { lock (_gate) return Read().Keys.ToArray(); } }
    public string Load(string gameId) { lock (_gate) return Read()[gameId]; }
    public void Save(string gameId, string json)
    {
        lock (_gate)
        {
            var snapshots = Read();
            snapshots[gameId] = json;
            SaveAll(snapshots);
        }
    }
    public void SaveAll(IReadOnlyDictionary<string, string> snapshots)
    {
        ArgumentNullException.ThrowIfNull(snapshots);
        lock (_gate)
        {
            var fullPath = Path.GetFullPath(_path);
            Directory.CreateDirectory(Path.GetDirectoryName(fullPath)!);
            var temporary = fullPath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllText(temporary, _format.Encode(snapshots));
                File.Move(temporary, fullPath, true);
            }
            finally { if (File.Exists(temporary)) File.Delete(temporary); }
        }
    }
    private Dictionary<string, string> Read() => File.Exists(_path)
        ? new Dictionary<string, string>(_format.Decode(File.ReadAllText(_path)), StringComparer.Ordinal)
        : new Dictionary<string, string>(StringComparer.Ordinal);
}
