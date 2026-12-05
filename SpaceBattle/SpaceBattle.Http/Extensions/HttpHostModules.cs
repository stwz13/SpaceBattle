using System.Reflection;

namespace SpaceBattle.Http;

internal static class HttpHostModules
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        foreach (var module in configuration.GetSection("Server:HostPlugins").GetChildren())
        {
            if (string.IsNullOrWhiteSpace(module.Value)) continue;
            var assembly = Assembly.LoadFrom(Path.GetFullPath(module.Value, AppContext.BaseDirectory));
            var types = assembly.GetExportedTypes().Where(type => type.IsClass && !type.IsAbstract
                && typeof(IHttpHostModule).IsAssignableFrom(type)).ToArray();
            if (types.Length == 0) throw new FormatException($"Host package '{module.Key}' has no HTTP host module.");
            foreach (var type in types) ((IHttpHostModule)Activator.CreateInstance(type)!).Configure(services, configuration);
        }
    }
}
