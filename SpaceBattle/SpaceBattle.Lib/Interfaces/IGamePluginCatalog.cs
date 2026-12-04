namespace SpaceBattle.Lib;

public interface IGamePluginCatalog
{
    IReadOnlyList<string> Names { get; }
    GamePluginPackage Load(string name);
}
