using SpaceBattle.Lib;

internal sealed class SinglePackage(GamePluginPackage package) : IGamePluginCatalog
{
    public IReadOnlyList<string> Names { get; } = [package.Name];
    public GamePluginPackage Load(string name) =>
        name == package.Name ? package : throw new KeyNotFoundException(name);
}
