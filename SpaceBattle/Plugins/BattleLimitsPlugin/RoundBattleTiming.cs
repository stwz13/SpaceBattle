using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal sealed class RoundBattleTiming(IProjectileLifecycle projectiles, BattleLimits limits, IBattleRounds rounds) : IBattleTiming
{
    private Dictionary<string, long> _firstMovementRound = new(StringComparer.Ordinal);

    public bool RequestsDraw() => rounds.Number >= limits.BattleRounds;

    public void ExpireProjectiles(IReadOnlyCollection<IGameItem> items)
    {
        var flying = items.Where(projectiles.IsFlying)
            .ToDictionary(item => (string)item.GetProperty(SerializationDependencies.IdProperty), StringComparer.Ordinal);
        foreach (var id in _firstMovementRound.Keys.Where(id => !flying.ContainsKey(id)).ToArray())
            _firstMovementRound.Remove(id);
        foreach (var (id, item) in flying)
        {
            if (_firstMovementRound.TryAdd(id, rounds.Number) || rounds.Number - _firstMovementRound[id] < limits.ProjectileRounds)
                continue;
            projectiles.Retire(item);
            _firstMovementRound.Remove(id);
        }
    }

    public JsonNode? Save() => JsonSerializer.SerializeToNode(_firstMovementRound);

    public void Restore(JsonNode data)
    {
        var restored = data.Deserialize<Dictionary<string, long>>() ?? throw new FormatException("Missing projectile rounds.");
        if (restored.Values.Any(round => round < 0)) throw new FormatException("Invalid projectile round.");
        _firstMovementRound = restored;
    }
}
