using System.Runtime.CompilerServices;

namespace SpaceBattle.Lib;

internal sealed class PluginBindingsStep(IGamePluginServices services,
    ConditionalWeakTable<GamePluginPackage.ServiceFactory, Lazy<object>> shared) : IGamePluginBuildStep
{
    public void Apply(IReadOnlyList<GamePluginPackage> packages)
    {
        foreach (var (key, factory) in packages.SelectMany(package => package.Commands))
            IoCRegistrar.Register(key, args => factory(services, args));
        foreach (var (key, factory) in packages.SelectMany(package => package.Services))
            IoCRegistrar.Register(key, _ => Resolve(key, factory));
    }

    [ThreadStatic] private static Stack<(IGamePluginServices Scope, string Key)>? _resolving;

    private object Resolve(string key, GamePluginPackage.ServiceFactory factory)
    {
        var stack = _resolving ??= new();
        if (stack.Contains((services, key)))
            throw new InvalidOperationException($"Recursive service resolution: {string.Join(" -> ", stack.Reverse().Select(x => x.Key).Append(key))}");
        stack.Push((services, key));
        try
        {
            return factory.Shared
                ? shared.GetValue(factory, entry => new Lazy<object>(() => entry.Create(services))).Value
                : factory.Create(services);
        }
        finally { stack.Pop(); }
    }
}
