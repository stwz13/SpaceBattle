using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class LegacyServerConfigurationAdapter
{
    public static ServerOptions Bind(IConfiguration profile) => new()
    {
        Threads = Read<ThreadOptions>(profile, nameof(ServerOptions.Threads)),
        Queues = Read<QueueOptions>(profile, nameof(ServerOptions.Queues)),
        Scheduling = Read<SchedulerOptions>(profile, nameof(ServerOptions.Scheduling)),
        Placement = Read<PlacementOptions>(profile, nameof(ServerOptions.Placement)),
        Authorization = Read<AuthorizationOptions>(profile, nameof(ServerOptions.Authorization)),
        Snapshots = Read<SnapshotOptions>(profile, nameof(ServerOptions.Snapshots)),
        World = Read<WorldOptions>(profile, nameof(ServerOptions.World))
    };

    private static T Read<T>(IConfiguration profile, string name) where T : class, new()
    {
        var section = profile.GetSection(name);
        // Select entire fields before binding to avoid merging old array tails.
        var legacy = typeof(T).GetProperties()
            .Where(field => !section.GetSection(field.Name).Exists())
            .Select(field => field.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var values = profile.AsEnumerable().Where(pair => legacy.Contains(pair.Key.Split(':')[0]));
        return new ConfigurationBuilder()
            .AddInMemoryCollection(values)
            .AddInMemoryCollection(section.AsEnumerable(makePathsRelative: true))
            .Build().Get<T>() ?? new T();
    }
}
