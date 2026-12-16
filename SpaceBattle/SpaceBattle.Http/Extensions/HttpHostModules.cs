using System.Reflection;

namespace SpaceBattle.Http;

internal static class HttpHostModules
{
    private const string Prefix = "SpaceBattle.HostPackage.";

    public static void Configure(IServiceCollection services, IConfiguration configuration, Action registerServer)
    {
        var types = HostProfileReader.Read(configuration, Packages(configuration)).SelectMany(package => Discover(package.Name, package.Path))
            .Distinct().ToArray();
        var modules = new List<IHttpHostModule>();
        var initial = services.ToArray();
        try
        {
            foreach (var type in types)
            {
                var module = (IHttpHostModule)Activator.CreateInstance(type)!;
                modules.Add(module);
                module.Configure(services, configuration);
            }
            registerServer();
            foreach (var lifecycle in modules.OfType<IHttpServerLifecycleModule>()) lifecycle.RegisterAfterServer(services);
        }
        catch
        {
            services.Clear();
            foreach (var descriptor in initial) services.Add(descriptor);
            foreach (var resource in modules.OfType<IDisposable>().Reverse()) resource.Dispose();
            throw;
        }
    }

    private static IEnumerable<(string Name, string Path)> Packages(IConfiguration configuration)
    {
        foreach (var entry in configuration.GetSection("Server:HostPlugins").GetChildren())
            if (!string.IsNullOrWhiteSpace(entry.Value)) yield return (entry.Key, entry.Value);

        var metadata = typeof(HttpHostModules).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>().ToArray();
        var dependencies = metadata.ToLookup(attribute => attribute.Key, attribute => attribute.Value);
        bool Enabled(string name) => configuration.GetValue($"Server:Modules:{name}", true);
        foreach (var package in metadata
                     .Where(attribute => attribute.Key.StartsWith(Prefix, StringComparison.Ordinal)))
        {
            var name = package.Key[Prefix.Length..];
            if (Enabled(name) && dependencies["SpaceBattle.HostRequires." + name].All(key => Enabled(key!)))
                yield return (name, package.Value!);
        }
    }

    private static Type[] Discover(string name, string path)
    {
        var assembly = Assembly.LoadFrom(Path.GetFullPath(path, AppContext.BaseDirectory));
        var types = assembly.GetExportedTypes().Where(type => type.IsClass && !type.IsAbstract
            && typeof(IHttpHostModule).IsAssignableFrom(type)).ToArray();
        return types.Length == 0 ? throw new FormatException($"Host package '{name}' has no HTTP host module.") : types;
    }
}
