using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class HttpBattleEndpoint(WebApplication web, Action<BattleAccess> bind) : IBattleTransport, IAsyncDisposable
{
    public async Task<IAsyncDisposable> OpenAsync(BattleAccess access, string[] arguments)
    {
        bind(access);
        HttpApplication.Map(web);
        await web.StartAsync();
        return this;
    }

    public ValueTask DisposeAsync() => new(web.StopAsync());
}
