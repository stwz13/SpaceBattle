using System.Reflection;
using System.Runtime.Loader;
using SpaceBattle.Lib;

namespace SpaceBattle.Modules;

internal sealed class GameAssemblyPolicy(Func<AssemblyName, Assembly?>? shared)
{
    public Assembly? Resolve(AssemblyName name)
    {
        var contracts = typeof(SpaceBattle.Contracts.IGameModule).Assembly;
        if (name.Name == contracts.GetName().Name) return contracts;
        var integration = typeof(IGamePluginSource).Assembly;
        if (name.Name == integration.GetName().Name) return integration;
        var plugin = typeof(IGamePlugin).Assembly;
        if (name.Name == plugin.GetName().Name) return plugin;
        if (name.Name is "core" or "scopes" or "Platform.Runtime" ||
            name.Name?.EndsWith(".GameValues", StringComparison.Ordinal) == true)
            return AssemblyLoadContext.Default.LoadFromAssemblyName(name);
        return shared?.Invoke(name);
    }
}
