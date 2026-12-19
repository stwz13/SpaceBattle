using SpaceBattle.Lib;

namespace SpaceBattle.Dashboard;

internal static class LoadWorkloads
{
    private static readonly IReadOnlyDictionary<string, Func<Action>> Factories =
        new Dictionary<string, Func<Action>>(StringComparer.Ordinal)
        {
            ["inbox"] = static () => static () => { },
            ["messages"] = ParseMessage,
            ["collisions"] = TraceProjectiles
        };

    public static bool Contains(string? workload) => workload is not null && Factories.ContainsKey(workload);

    public static Action Create(string workload) => Factories[workload]();

    private static Action ParseMessage()
    {
        var parser = new JsonMessageParser();
        return () => parser.Parse("""{"gameId":"load-lab","command":"FleetOrder","args":{"id":"fighter","action":"Movement"}}""");
    }

    private static Action TraceProjectiles()
    {
        var detector = new SegmentProjectileCollisionDetector();
        IGameItem target = new GameItem(new Dictionary<string, object>());
        var paths = Enumerable.Range(1, 32).Select(index => (target,
            new MovementSegment(new Vector(index, index % 3), new Vector(index - 1, index % 3)))).ToArray();
        var projectile = new MovementSegment(new Vector(0, 0), new Vector(35, 0));
        return () => detector.FirstHit(projectile, paths);
    }
}
