using SpaceBattle.Http;

namespace SpaceBattle.Tests;

internal sealed class RecordingGameLocation : IGameLocation
{
    internal List<string> Requests { get; } = [];
    public bool HasRecoveredRoutes => false;
    public bool Recovered(string id) => false;
    public Task<Uri?> Locate(string id, CancellationToken cancellation)
    {
        Requests.Add(id);
        return Task.FromResult<Uri?>(new Uri("https://backup/"));
    }
}
