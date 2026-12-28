using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class HttpBattleEndpoint(WebApplication app) : IBattleTransport, IAsyncDisposable
{
    public async Task<IAsyncDisposable> OpenAsync(BattleAccess access, string[] arguments)
    {
        await app.StartAsync();
        return this;
    }

    public ValueTask DisposeAsync() => new(app.StopAsync());
}
