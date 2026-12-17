using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class ServerConfigurationOptions(IConfiguration section) : IServerModuleSettings
{
    private readonly IConfiguration _section = section ?? throw new ArgumentNullException(nameof(section));

    public T? Read<T>(string name) where T : class => _section.GetSection(name).Get<T>();

    public static ServerOptions Read(IConfigurationSection section, IEnumerable<IServerOptionsContributor> modules)
    {
        // Bind once so a running profile cannot see a mixture of two reloads.
        var values = section.AsEnumerable(makePathsRelative: true).ToArray();
        var profile = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var settings = new ServerConfigurationOptions(profile);
        var options = profile.Get<ServerOptions>() ?? new ServerOptions();
        options.ModuleSettings = settings;
        var builder = new ServerOptionsBuilder(options);
        foreach (var module in modules) builder.Configure(draft => module.Configure(draft, settings));
        return builder.Build();
    }
}
