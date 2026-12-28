namespace SpaceBattle.Lib;

public interface IGameCatalog : IGameRegistry, IGameCatalogView
{
    IExecutionRuntime Server { get; }
    new IReadOnlyCollection<IManagedGameHost> Games { get; }
    IReadOnlyCollection<IManagedGameHost> IGameCatalogView.Games => Games;
}
public interface IGameLifecycle
{
    IManagedGameHost Start(string id);
    IManagedGameHost Start(IManagedGame game);
}
public interface IServerSnapshots
{
    Task<IReadOnlyDictionary<string, string>> SnapshotAndStop(ISnapshotStore store);
    Task Restore(ISnapshotStore store);
}
public partial interface IGameRuntime : IGameCatalog, IGameLifecycle, IServerSnapshots { }
