namespace SpaceBattle.Lib;

public interface IGameCatalogView
{
    IReadOnlyCollection<IManagedGameHost> Games { get; }
}
