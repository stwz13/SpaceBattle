using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class EmptyPluginCatalog : IGamePluginCatalog
{
    public IReadOnlyList<string> Names => [];
    public GamePluginPackage Load(string name) => throw new KeyNotFoundException($"No provider for game plugin '{name}'.");
}
