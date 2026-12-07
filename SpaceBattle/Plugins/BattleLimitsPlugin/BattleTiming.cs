using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal sealed class BattleTiming(IProjectileLifecycle projectiles, BattleLimits? limits, IBattleElapsed clock) : IBattleTiming
{
    private readonly Dictionary<string, TimeSpan> _launches = new(StringComparer.Ordinal);

    public bool RequestsDraw() => limits is { } configured && clock.Elapsed >= TimeSpan.FromSeconds(configured.BattleSeconds);

    public JsonNode? Save() => limits is null ? null : JsonSerializer.SerializeToNode(_launches);

    public void Restore(JsonNode data)
    {
        _launches.Clear();
        foreach (var (id, elapsed) in data.Deserialize<Dictionary<string, TimeSpan>>()!)
            _launches.Add(id, elapsed);
    }

    public void ExpireProjectiles(IReadOnlyCollection<IGameItem> items)
    {
        if (limits is not { } configured) return;
        var flightLimit = TimeSpan.FromSeconds(configured.ProjectileSeconds);
        var elapsed = clock.Elapsed;
        var flying = items.Where(projectiles.IsFlying).ToDictionary(Id, StringComparer.Ordinal);
        foreach (var id in _launches.Keys.Where(id => !flying.ContainsKey(id)).ToArray())
            _launches.Remove(id);
        foreach (var (id, item) in flying)
        {
            if (_launches.TryAdd(id, elapsed) || elapsed - _launches[id] < flightLimit)
                continue;
            projectiles.Retire(item);
            _launches.Remove(id);
        }
    }

    private static string Id(IGameItem item) => (string)item.GetProperty(SerializationDependencies.IdProperty);
}
