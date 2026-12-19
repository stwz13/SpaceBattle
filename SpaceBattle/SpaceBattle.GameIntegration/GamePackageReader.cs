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
            var types = assembly.GetExportedTypes();
            var legacy = types.Where(type => !ApplicationModuleDiscovery.IsModule(type)).SelectMany(_catalog.Bind).ToArray();
            using var document = settings is null ? null : JsonDocument.Parse(settings);
            var builder = new ProfileBuilder();
            if (legacy.Length != 0) builder.Add(new GameApplicationModule(name, legacy));
            foreach (var module in ApplicationModuleDiscovery.Create(types)) builder.Add(module);
            using var profile = builder.Build().Start();
            var plugins = profile.GetAll<IGamePluginSource>().SelectMany(source => source.Create()).ToArray();
            if (plugins.Length == 0)
                throw new FormatException($"Game plugin '{name}' exports no IGamePlugin implementations or supported game modules.");
            return GamePluginPackage.Prepare(name, plugins, document?.RootElement ?? default);
        }
        catch (Exception error) when (error is IOException or InvalidDataException or BadImageFormatException or ReflectionTypeLoadException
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
