using System.Reflection;
using System.Runtime.Loader;
using SpaceBattle.Lib;

namespace SpaceBattle.Modules;

internal sealed class GamePluginLoadContext(string path, bool collectible = false, Func<AssemblyName, Assembly?>? shared = null)
    : AssemblyLoadContext(isCollectible: collectible)
{
    private static readonly Assembly Contract = typeof(IGamePlugin).Assembly;
    private readonly AssemblyDependencyResolver _resolver = new(path);

    protected override Assembly? Load(AssemblyName name)
    {
        var api = typeof(SpaceBattle.Contracts.IGameModule).Assembly;
        if (name.Name == api.GetName().Name) return api;
        if (name.Name == Contract.GetName().Name)
            return Contract;
        if (name.Name is "core" or "scopes" or "Platform.Runtime" or "Platform.Contracts" || name.Name?.EndsWith(".GameValues", StringComparison.Ordinal) == true)
            return Default.LoadFromAssemblyName(name);

        if (shared?.Invoke(name) is { } contract) return contract;
        var dependency = _resolver.ResolveAssemblyToPath(name);
        return dependency is null ? null : LoadFromAssemblyPath(dependency);
    }

    protected override nint LoadUnmanagedDll(string name)
    {
        var dependency = _resolver.ResolveUnmanagedDllToPath(name);
        return dependency is null ? 0 : LoadUnmanagedDllFromPath(dependency);
    }
}
