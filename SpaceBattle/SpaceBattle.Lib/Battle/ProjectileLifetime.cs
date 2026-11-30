namespace SpaceBattle.Lib;

internal sealed class ProjectileLifetime
{
    private readonly Func<TimeSpan, bool> _isExpired;
    private readonly Dictionary<string, TimeSpan> _launches;

    public ProjectileLifetime(Func<TimeSpan, bool> isExpired, IReadOnlyDictionary<string, TimeSpan>? restored)
    {
        _isExpired = isExpired ?? throw new ArgumentNullException(nameof(isExpired));
        _launches = new Dictionary<string, TimeSpan>(restored ?? new Dictionary<string, TimeSpan>(), StringComparer.Ordinal);
    }

    public IEnumerable<IGameItem> Expired(IEnumerable<IGameItem> projectiles, TimeSpan elapsed)
    {
        var flying = projectiles.ToDictionary(item => (string)item.GetProperty(SerializationDependencies.IdProperty),
            StringComparer.Ordinal);
        foreach (var id in _launches.Keys.Where(id => !flying.ContainsKey(id)).ToArray()) _launches.Remove(id);
        foreach (var (id, item) in flying)
        {
            if (_launches.TryAdd(id, elapsed)) continue;
            if (_isExpired(elapsed - _launches[id])) yield return item;
        }
    }

    public IReadOnlyDictionary<string, TimeSpan> Save() => _launches;
}
