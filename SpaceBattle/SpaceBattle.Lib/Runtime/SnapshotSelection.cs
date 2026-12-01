namespace SpaceBattle.Lib;

internal sealed class SnapshotSelection(ISnapshotStore source, Func<IEnumerable<string>, IEnumerable<string>> select) : ISnapshotStore
{
    private readonly ISnapshotStore _source = source ?? throw new ArgumentNullException(nameof(source));
    private readonly Func<IEnumerable<string>, IEnumerable<string>> _select = select ?? throw new ArgumentNullException(nameof(select));

    public IReadOnlyCollection<string> GameIds => _select(_source.GameIds).ToArray();
    public void Save(string gameId, string json) => _source.Save(gameId, json);
    public string Load(string gameId) => _source.Load(gameId);
}
