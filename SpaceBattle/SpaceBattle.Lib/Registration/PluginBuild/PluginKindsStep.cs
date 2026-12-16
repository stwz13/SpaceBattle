using App;

namespace SpaceBattle.Lib;

internal sealed class PluginKindsStep(GamePluginPackage[] active) : IGamePluginBuildStep
{
    public void Apply(IReadOnlyList<GamePluginPackage> packages)
    {
        var kinds = packages.SelectMany(package => package.ItemKinds).ToDictionary(kind => kind.Name, StringComparer.Ordinal);
        var inherited = TransactionScopeBindings.Inherited().SelectMany(bindings => bindings.Keys).ToHashSet(StringComparer.Ordinal);
        var properties = packages.SelectMany(package => package.ItemProperties)
            .ToLookup(entry => entry.Kind, entry => entry.Property, StringComparer.Ordinal);
        foreach (var kind in kinds.Values)
        {
            if (inherited.Contains(SerializationDependencies.Schema(kind.Name)))
                throw new InvalidOperationException($"The item kind '{kind.Name}' already exists.");
            if (!active.Any(package => package.ItemKinds.Any(existing => existing.Name == kind.Name))
                && Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage).GetSnapshot()
                    .Any(item => GameItemProperties.Read<string>(item, SerializationDependencies.KindProperty) == kind.Name))
                throw new InvalidOperationException($"A game object already uses kind '{kind.Name}'.");
            var fields = kind.Properties.Concat(properties[kind.Name])
                .GroupBy(property => property.TrimEnd('?'), StringComparer.Ordinal)
                .Select(group => group.Contains(group.Key, StringComparer.Ordinal) ? group.Key : group.First());
            new RegisterIoCDependencyItemKind(kind.Name, fields.ToArray()).Execute();
        }
        IoCRegistrar.Register(RegisterIoCDependencyGamePlugins.CreateKindPolicy, _ => (Func<string, bool>)(kind =>
            (!kinds.TryGetValue(kind, out var descriptor) || !descriptor.ServerManaged) &&
            (!ScopeExecution.TryResolve<Func<string, bool>>(GamePluginDependencies.ItemCreation.Key, out var allows) || allows(kind))));
    }
}
