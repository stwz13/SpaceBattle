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
            IoCRegistrar.Register(key, _ => factory.Shared
                ? shared.GetValue(factory, entry => new Lazy<object>(() => entry.Create(services))).Value
                : factory.Create(services));
    }
}
