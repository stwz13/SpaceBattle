using System.Reflection;
using System.Runtime.Loader;
using Platform.Contracts;

namespace Platform.Loader;

public sealed class PackageLoadContext(string path, bool collectible, Func<AssemblyName, Assembly?>? shared = null)
    : AssemblyLoadContext(isCollectible: collectible)
{
    private readonly AssemblyDependencyResolver _resolver = new(path);
    private static readonly Assembly Contract = typeof(IApplicationModule).Assembly;

    public Assembly Read(string path, bool memory)
    {
        if (!memory) return LoadFromAssemblyPath(path);
        using var stream = File.OpenRead(path);
        return LoadFromStream(stream);
    }

    protected override Assembly? Load(AssemblyName name)
    {
        if (name.Name == Contract.GetName().Name) return Contract;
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
