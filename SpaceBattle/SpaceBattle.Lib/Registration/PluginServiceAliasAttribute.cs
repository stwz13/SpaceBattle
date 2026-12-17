using System.Reflection;
using System.Runtime.Loader;

namespace SpaceBattle.Lib;

/// <summary>Compatibility exports belong to installed, shared contract assemblies.
/// Dynamically loaded plugin assemblies cannot authorize their own reserved keys.</summary>
[AttributeUsage(AttributeTargets.Assembly, AllowMultiple = true)]
public sealed class PluginServiceAliasAttribute(Type contract, string key, string alias, bool shared = false) : Attribute
{
    internal Type Contract { get; } = contract ?? throw new ArgumentNullException(nameof(contract));
    internal string Key { get; } = key ?? throw new ArgumentNullException(nameof(key));
    internal string Alias { get; } = alias ?? throw new ArgumentNullException(nameof(alias));
    internal bool Shared { get; } = shared;

    internal static PluginServiceAliasAttribute[] For(Type type)
    {
        var owner = type.IsGenericType && type.GetGenericTypeDefinition() == typeof(Func<>)
            ? type.GenericTypeArguments[0].Assembly : type.Assembly;
        if (AssemblyLoadContext.GetLoadContext(owner) != AssemblyLoadContext.Default) return [];
        return owner.GetCustomAttributes<PluginServiceAliasAttribute>()
            .Where(attribute => attribute.Contract == type).ToArray();
    }
}
