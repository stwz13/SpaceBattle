using System.Reflection;
using System.Runtime.Loader;

namespace SpaceBattle.Lib;

/// <summary>Lifetime declarations belong to installed, shared contract assemblies.
/// Dynamically loaded plugin assemblies cannot authorize their own reserved keys.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class PluginServiceLifetimeAttribute(Type contract, string key, bool shared = false) : Attribute
{
    internal Type Contract { get; } = contract ?? throw new ArgumentNullException(nameof(contract));
    internal string Key { get; } = key ?? throw new ArgumentNullException(nameof(key));
    internal bool Shared { get; } = shared;

    internal static PluginServiceLifetimeAttribute[] For(Type type)
    {
        var owner = type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Func<>)
            ? type.GenericTypeArguments[0].Assembly : type.Assembly;
        if (AssemblyLoadContext.GetLoadContext(owner) != AssemblyLoadContext.Default) return [];
        return owner.GetCustomAttributes<PluginServiceLifetimeAttribute>()
            .Where(attribute => attribute.Contract == type).ToArray();
    }
}
