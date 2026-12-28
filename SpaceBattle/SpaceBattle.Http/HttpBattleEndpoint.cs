using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class HttpBattleEndpoint(WebApplication app, HttpGameServices games) : IBattleEndpoint
{
    public CancellationToken Stopping => app.Lifetime.ApplicationStopping;
    public Task Transfer(string id, string destination) => games.Transfer(id, destination);
    public async ValueTask DisposeAsync()
    {
        try { await app.StopAsync(); }
        finally { await app.DisposeAsync(); }
    }
}
