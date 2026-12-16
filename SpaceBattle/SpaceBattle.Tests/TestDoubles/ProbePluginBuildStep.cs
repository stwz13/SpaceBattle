using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class ProbePluginBuildStep(Action<IReadOnlyList<GamePluginPackage>> apply) : IGamePluginBuildStep
{
    public void Apply(IReadOnlyList<GamePluginPackage> packages) => apply(packages);
}
