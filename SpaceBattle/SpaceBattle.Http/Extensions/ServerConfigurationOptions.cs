using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class ServerConfigurationOptions(IConfiguration section) : IServerModuleSettings
{
    private readonly IConfiguration _section = section ?? throw new ArgumentNullException(nameof(section));

    public T? Read<T>(string name) where T : class => _section.GetSection(name).Get<T>();

    public static ServerOptions Read(IConfiguration section)
    {
        var options = section.Get<ServerOptions>() ?? new ServerOptions();
        options.ModuleSettings = new ServerConfigurationOptions(section);
        return options;
    }
}
