using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class ServerConfigurationOptions(IConfiguration section) : IServerModuleSettings
{
    private readonly IConfiguration _section = section ?? throw new ArgumentNullException(nameof(section));

    public T? Read<T>(string name) where T : class => _section.GetSection(name).Get<T>();

    public static ServerOptions Read(IConfigurationSection section, IEnumerable<IServerOptionsContributor> modules)
    {
        // Bind once so a running profile cannot see a mixture of two reloads.
        var values = section.AsEnumerable(makePathsRelative: true).ToArray();
        var profile = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var settings = new ServerConfigurationOptions(profile);
        var grouped = typeof(ServerOptions).GetProperties()
            .Where(property => !property.CanWrite)
            .SelectMany(group => group.PropertyType.GetProperties()
                .Where(field => profile.GetSection(group.Name).GetSection(field.Name).Exists()))
            .Select(field => field.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var source = new ConfigurationBuilder().AddInMemoryCollection(
            values.Where(pair => !grouped.Contains(pair.Key.Split(':')[0]))).Build();
        var options = source.Get<ServerOptions>() ?? new ServerOptions();
        options.ModuleSettings = settings;
        foreach (var module in modules) module.Configure(options, settings);
        return options;
    }
}
