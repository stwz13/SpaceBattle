namespace SpaceBattle.Lib;

internal sealed class PluginCompatibilityStep : IGamePluginBuildStep
{
    public void Apply(IReadOnlyList<GamePluginPackage> packages)
    {
        var inherited = TransactionScopeBindings.Inherited().SelectMany(bindings => bindings.Keys);
        GamePluginCompatibility.ValidateKeys(packages, inherited);
    }
}
