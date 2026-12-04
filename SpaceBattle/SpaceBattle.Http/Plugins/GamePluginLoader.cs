using System.Collections.Concurrent;
using System.Reflection;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class GamePluginLoader(IConfiguration configuration)
{
    private readonly ConcurrentDictionary<(string Name, string Path), Lazy<GamePluginPackage>> _packages = new();

    public GamePluginPackage Load(string name)
    {
        var path = configuration.GetSection("Server:GamePlugins:Packages").GetChildren()
            .FirstOrDefault(entry => string.Equals(entry.Key, name, StringComparison.Ordinal))?.Value;
        if (string.IsNullOrWhiteSpace(path))
            throw new KeyNotFoundException($"Unknown game plugin '{name}'.");

        var key = (Name: name, Path: Path.GetFullPath(path, AppContext.BaseDirectory));
        var package = _packages.GetOrAdd(key, entry => new Lazy<GamePluginPackage>(() => Read(entry.Name, entry.Path)));
        try { return package.Value; }
        catch
        {
            _packages.TryRemove(new KeyValuePair<(string, string), Lazy<GamePluginPackage>>(key, package));
            throw;
        }
    }

    private static GamePluginPackage Read(string name, string path)
    {
        try
        {
            var assembly = new CommandPluginLoadContext(path).LoadFromAssemblyPath(path);
            var plugins = assembly.GetExportedTypes().Where(type => type.IsClass && !type.IsAbstract
                && !type.ContainsGenericParameters && typeof(IGamePlugin).IsAssignableFrom(type)).ToArray();
            if (plugins.Length == 0)
                throw new FormatException($"Game plugin '{name}' exports no IGamePlugin implementations.");
            return GamePluginPackage.Prepare(name, plugins.Select(type => (IGamePlugin)Activator.CreateInstance(type)!));
        }
        catch (Exception error) when (error is IOException or BadImageFormatException or ReflectionTypeLoadException
            or TargetInvocationException or MissingMethodException or ArgumentException or InvalidOperationException)
        {
            throw new FormatException($"Cannot prepare game plugin '{name}': {error.Message}", error);
        }
    }
}
