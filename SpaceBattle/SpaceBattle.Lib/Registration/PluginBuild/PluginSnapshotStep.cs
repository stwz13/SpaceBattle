namespace SpaceBattle.Lib;

internal sealed class PluginSnapshotStep : IGamePluginBuildStep
{
    public IReadOnlyDictionary<string, GamePluginSnapshotSection> Sections { get; private set; } =
        new Dictionary<string, GamePluginSnapshotSection>(StringComparer.Ordinal);

    public void Apply(IReadOnlyList<GamePluginPackage> packages)
    {
        Sections = packages.SelectMany(package => package.SnapshotSections).ToDictionary(StringComparer.Ordinal);
    }
}
