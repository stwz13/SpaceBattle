using ICommand = Platform.Runtime.ICommand;
using App;

namespace SpaceBattle.Lib;

internal sealed class PluginAdaptersStep(IGamePluginServices services) : IGamePluginBuildStep
{
    public void Apply(IReadOnlyList<GamePluginPackage> packages)
    {
        var properties = packages.SelectMany(package => package.GeneratedProperties).ToArray();
        foreach (var package in packages)
            GeneratedStrategyRegistration.Execute(package.GeneratedViews, package.GeneratedCommands, properties);
        foreach (var (key, resolve) in packages.SelectMany(package => package.DependenciesByKey))
            IoCRegistrar.Register(key, args => resolve(services, args));
        BindPropertyWriters(packages);
    }

    private void BindPropertyWriters(IEnumerable<GamePluginPackage> composition)
    {
        var writers = composition.SelectMany(package => package.PropertyWriters).ToDictionary();
        if (writers.Count == 0) return;
        var fallback = Ioc.Resolve<Func<System.Reflection.PropertyInfo, IGameItem, object, ICommand>>(GeneratedNames.PropertyWriter);
        IoCRegistrar.Register(GeneratedNames.PropertyWriter, _ =>
            (Func<System.Reflection.PropertyInfo, IGameItem, object, ICommand>)((property, item, value) =>
            {
                var original = fallback(property, item, value);
                return writers.TryGetValue((property.DeclaringType!, property.Name), out var write)
                    ? write(services, item, value, original) : original;
            }));
    }
}
