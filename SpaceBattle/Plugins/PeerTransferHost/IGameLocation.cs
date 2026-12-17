namespace SpaceBattle.Http;

internal interface IGameLocation
{
    Task<Uri?> Locate(string id, CancellationToken cancellation);
}
