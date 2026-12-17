using SpaceBattle.Modules;
using System.Collections.Concurrent;
using System.Reflection;
using SpaceBattle.Contracts;
using System.Text.Json;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class GamePluginLoader(IConfiguration configuration, PublishedPluginFiles published,
    IEnumerable<GamePluginPackage> installed) : IGamePluginCatalog
{
    private readonly ConcurrentDictionary<string, Lazy<GamePluginPackage>> _packages = new(StringComparer.Ordinal);

    private readonly IReadOnlyDictionary<string, GamePluginPackage> _installed =
        installed.ToDictionary(package => package.Name, StringComparer.Ordinal);

    private IEnumerable<IConfigurationSection> Configured =>
        configuration.GetSection("Server:GamePlugins:Packages").GetChildren();

    public IReadOnlyList<string> Names => Configured.Select(entry => entry.Key).Concat(published.Names()).Concat(_installed.Keys)
        .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();

    public async Task Publish(string name, Stream dll, CancellationToken cancellation)
    {
        if (_installed.ContainsKey(name) || Configured.Any(entry => entry.Key == name))
            throw new InvalidOperationException("That plugin version already exists.");
        await published.Publish(name, dll, (id, path) => Read(id, path, validateOnly: true), cancellation);
    }

    public GamePluginPackage Load(string name)
    {
        if (_installed.TryGetValue(name, out var provided))
        {
            if (Configured.Any(entry => entry.Key == name) || published.Names().Contains(name, StringComparer.Ordinal))
                throw new InvalidOperationException($"More than one source provides game plugin '{name}'.");
            return provided;
        }
        var package = _packages.GetOrAdd(name, id => new Lazy<GamePluginPackage>(() => Read(id, Find(id))));
        try { return package.Value; }
        catch
        {
            _packages.TryRemove(new KeyValuePair<string, Lazy<GamePluginPackage>>(name, package));
            throw;
        }
    }

    private string Find(string name)
    {
        var configured = Configured.FirstOrDefault(entry => entry.Key == name)?.Value;
        if (!string.IsNullOrWhiteSpace(configured)) return Path.GetFullPath(configured, AppContext.BaseDirectory);

        var uploaded = published.AssemblyPath(name);
        if (File.Exists(Path.Combine(Path.GetDirectoryName(uploaded)!, "package")) && File.Exists(uploaded)) return uploaded;
        throw new KeyNotFoundException($"Unknown game plugin '{name}'.");
    }

    private Assembly? SharedAssembly(AssemblyName name)
    {
        var path = configuration[$"Server:GamePlugins:SharedAssemblies:{name.Name}"];
        if (string.IsNullOrWhiteSpace(path)) return null;
        var fullPath = Path.GetFullPath(path, AppContext.BaseDirectory);
        if (!AssemblyName.ReferenceMatchesDefinition(name, AssemblyName.GetAssemblyName(fullPath)))
            throw new FormatException($"The configured shared assembly '{fullPath}' does not implement '{name.Name}'.");
        return Assembly.LoadFrom(fullPath);
    }

    private static Assembly LoadAssembly(GamePluginLoadContext context, string path, bool validateOnly)
    {
        if (!validateOnly) return context.LoadFromAssemblyPath(path);
        using var stream = File.OpenRead(path);
        return context.LoadFromStream(stream);
    }

    private GamePluginPackage Read(string name, string path, bool validateOnly = false)
    {
        GamePluginLoadContext? context = null;
        try
        {
            context = new GamePluginLoadContext(path, validateOnly, SharedAssembly);
            var assembly = LoadAssembly(context, path, validateOnly);
            var plugins = assembly.GetExportedTypes().Where(type => type.IsClass && !type.IsAbstract
                && !type.ContainsGenericParameters && (typeof(IGamePlugin).IsAssignableFrom(type) || typeof(IGameModule).IsAssignableFrom(type)
                    || typeof(IDataGameModule).IsAssignableFrom(type))).ToArray();
            if (plugins.Length == 0)
                throw new FormatException($"Game plugin '{name}' exports no IGamePlugin implementations.");
            var settings = configuration[$"Server:GamePlugins:Settings:{name}"];
            using var document = settings is null ? null : JsonDocument.Parse(settings);
            return GamePluginPackage.Prepare(name, plugins.Select(type => Activator.CreateInstance(type)!)
                .Select(instance => instance as IGamePlugin ?? new GameModuleAdapter(
                    instance as IGameModule ?? new JsonModuleAdapter((IDataGameModule)instance))),
                document?.RootElement ?? default);
        }
        catch (Exception error) when (error is IOException or BadImageFormatException or ReflectionTypeLoadException
            or TargetInvocationException or MissingMethodException or ArgumentException or InvalidOperationException or JsonException)
        {
            throw new FormatException($"Cannot prepare game plugin '{name}': {error.Message}", error);
        }
        finally
        {
            if (validateOnly) context?.Unload();
        }
    }

}
