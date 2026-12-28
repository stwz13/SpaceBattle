using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class ServerConfigurationOptions(IConfiguration section) : IBattleModuleSettings
{
    private readonly IConfiguration _section = section ?? throw new ArgumentNullException(nameof(section));

    public T? Read<T>(string name) where T : class => _section.GetSection(name).Get<T>();

    public static BattleOptions Read(IConfigurationSection section, IEnumerable<IBattleOptionsContributor> modules)
    {
        // Bind once so a running profile cannot see a mixture of two reloads.
        var values = section.AsEnumerable(makePathsRelative: true).ToArray();
        var profile = new ConfigurationBuilder().AddInMemoryCollection(values).Build();
        var settings = new ServerConfigurationOptions(profile);
        var options = profile.Get<BattleOptions>() ?? new BattleOptions();
        options.ModuleSettings = settings;
        var builder = new BattleOptionsBuilder(options);
        foreach (var module in modules) builder.Configure(draft => module.Configure(draft, settings));
        return builder.Build();
    }
}
