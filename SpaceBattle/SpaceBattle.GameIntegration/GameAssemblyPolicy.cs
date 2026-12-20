using System.Reflection;
using System.Runtime.Loader;
using SpaceBattle.Lib;

namespace SpaceBattle.Modules;

internal sealed class GameAssemblyPolicy(Func<AssemblyName, Assembly?>? shared)
{
    private static readonly Dictionary<string, Assembly> Contracts = new[]
    {
        typeof(SpaceBattle.Contracts.IGameModule).Assembly,
        typeof(IGamePluginSource).Assembly,
        typeof(IGamePlugin).Assembly
    }.ToDictionary(assembly => assembly.GetName().Name!, StringComparer.Ordinal);

    private static readonly HashSet<string> SharedNames = new(StringComparer.Ordinal)
    {
        "core", "scopes", "Platform.Runtime"
    };

    public Assembly? Resolve(AssemblyName name)
    {
        if (name.Name is { } id && Contracts.TryGetValue(id, out var contract)) return contract;
        if (SharedNames.Contains(name.Name!) ||
            name.Name?.EndsWith(".GameValues", StringComparison.Ordinal) == true)
            return AssemblyLoadContext.Default.LoadFromAssemblyName(name);
        return shared?.Invoke(name);
    }
}
