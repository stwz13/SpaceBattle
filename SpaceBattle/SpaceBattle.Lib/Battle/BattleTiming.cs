using System.Text.Json;

namespace SpaceBattle.Lib;

internal sealed class BattleTiming(BattleRuleContext context, BattleLimits limits,
    BattleClock clock, Dictionary<string, TimeSpan> launches)
{
    private readonly TimeSpan _battleLimit = TimeSpan.FromSeconds(limits.BattleSeconds);
    private readonly TimeSpan _flightLimit = TimeSpan.FromSeconds(limits.ProjectileSeconds);

    public BattleRuleHooks Hooks() => new(
        Activate: progress =>
        {
            if (progress.HasStarted)
                clock.Start();
        },
        Suspend: clock.Pause,
        BeforeMovement: ExpireProjectiles,
        RequestsDraw: () => clock.Elapsed >= _battleLimit,
        Save: () => JsonSerializer.SerializeToNode(new BattleTimingSnapshot(clock.Elapsed, launches)));

    private void ExpireProjectiles(IReadOnlyCollection<IGameItem> items)
    {
        clock.Start();
        var elapsed = clock.Elapsed;
        var flying = items.Where(context.IsFlyingProjectile).ToDictionary(Id, StringComparer.Ordinal);
        foreach (var id in launches.Keys.Where(id => !flying.ContainsKey(id)).ToArray())
            launches.Remove(id);
        foreach (var (id, item) in flying)
        {
            if (launches.TryAdd(id, elapsed) || elapsed - launches[id] < _flightLimit)
                continue;

            context.RetireProjectile(item);
            launches.Remove(id);
        }
    }

    private static string Id(IGameItem item) => (string)item.GetProperty(SerializationDependencies.IdProperty);
}
