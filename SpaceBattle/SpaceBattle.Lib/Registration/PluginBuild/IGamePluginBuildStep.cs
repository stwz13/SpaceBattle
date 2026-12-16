namespace SpaceBattle.Lib;

/// <summary>Runs synchronously in a private candidate scope. Only register bindings or validate declarations.</summary>
public interface IGamePluginBuildStep
{
    void Apply(IReadOnlyList<GamePluginPackage> packages);
}
