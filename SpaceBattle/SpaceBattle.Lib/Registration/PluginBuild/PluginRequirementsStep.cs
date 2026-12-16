namespace SpaceBattle.Lib;

internal sealed class PluginRequirementsStep : IGamePluginBuildStep
{
    public void Apply(IReadOnlyList<GamePluginPackage> packages)
    {
        var bindings = TransactionScopeBindings.Inherited().SelectMany(scope => scope.Keys).ToHashSet(StringComparer.Ordinal);
        foreach (var key in packages.SelectMany(package => package.RequiredKeys).Distinct(StringComparer.Ordinal))
            if (!bindings.Contains(key)) throw new InvalidOperationException($"No plugin provides required dependency '{key}'.");
    }
}
