using System.Reflection;
using System.Text.Json;
using SpaceBattle.Contracts;
using SpaceBattle.Lib;

namespace SpaceBattle.Modules;

public sealed class GamePackageReader : IGamePackageReader
{
    private readonly IReadOnlyList<IGameCapability> _capabilities;
    public GamePackageReader() : this([]) { }
    public GamePackageReader(IEnumerable<IGameCapability> capabilities)
    {
        var registered = capabilities.ToArray();
        _capabilities = registered.OfType<IMatchSchedules>().Any() ? registered : [new MatchSchedules(), .. registered];
    }

    private static Assembly LoadAssembly(GamePluginLoadContext context, string path, bool validateOnly)
    {
        if (!validateOnly) return context.LoadFromAssemblyPath(path);
        using var stream = File.OpenRead(path);
        return context.LoadFromStream(stream);
    }

    public GamePluginPackage Read(string name, string path, string? settings = null,
        Func<AssemblyName, Assembly?>? shared = null, bool validateOnly = false)
    {
        GamePluginLoadContext? context = null;
        try
        {
            var absolute = Path.GetFullPath(path);
            context = new GamePluginLoadContext(absolute, validateOnly, shared);
            var assembly = LoadAssembly(context, absolute, validateOnly);
            var plugins = assembly.GetExportedTypes().Where(type => type.IsClass && !type.IsAbstract
                && !type.ContainsGenericParameters && (typeof(IGamePlugin).IsAssignableFrom(type) || typeof(IGameModule).IsAssignableFrom(type)
                    || typeof(IDataGameModule).IsAssignableFrom(type))).ToArray();
            if (plugins.Length == 0)
                throw new FormatException($"Game plugin '{name}' exports no IGamePlugin implementations or supported game modules.");
            using var document = settings is null ? null : JsonDocument.Parse(settings);
            return GamePluginPackage.Prepare(name, plugins.Select(type => Activator.CreateInstance(type)!)
                .Select(instance => instance as IGamePlugin ?? new GameModuleAdapter(
                    instance as IGameModule ?? new JsonModuleAdapter((IDataGameModule)instance) { Capabilities = _capabilities })),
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
