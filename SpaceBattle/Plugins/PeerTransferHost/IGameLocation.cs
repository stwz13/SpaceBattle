namespace SpaceBattle.Http;

internal interface IGameLocation
{
    bool HasRecoveredRoutes { get; }
    bool Recovered(string id);
    Task<Uri?> Locate(string id, CancellationToken cancellation);
}
