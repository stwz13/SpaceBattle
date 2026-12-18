using Platform.Loader;
using System.Reflection;
using System.Text.Json;
using SpaceBattle.Contracts;
using SpaceBattle.Lib;

namespace SpaceBattle.Modules;

public sealed class GamePackageReader : IGamePackageReader
{
    private readonly GameExportCatalog _catalog;
    public GamePackageReader() : this([], []) { }
    public GamePackageReader(IEnumerable<IGameCapability> capabilities) : this(capabilities, []) { }
    public GamePackageReader(IEnumerable<IGameCapability> capabilities, IEnumerable<IGameExportAdapter> adapters)
        => _catalog = new GameExportCatalog(capabilities, adapters);

    public GamePluginPackage Read(string name, string path, string? settings = null,
        Func<AssemblyName, Assembly?>? shared = null, bool validateOnly = false)
    {
        PackageLoadContext? context = null;
        try
        {
            var absolute = Path.GetFullPath(path);
            context = new PackageLoadContext(absolute, validateOnly, new GameAssemblyPolicy(shared).Resolve);
            var assembly = context.Read(absolute, validateOnly);
            var plugins = assembly.GetExportedTypes().SelectMany(_catalog.Bind).ToArray();
            if (plugins.Length == 0)
                throw new FormatException($"Game plugin '{name}' exports no IGamePlugin implementations or supported game modules.");
            using var document = settings is null ? null : JsonDocument.Parse(settings);
            return GamePluginPackage.Prepare(name, plugins.Select(create => create()),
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
