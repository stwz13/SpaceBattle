using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class HttpBattleEndpoint : IBattleTransport, IAsyncDisposable
{
    private WebApplication _web = null!;
    private IBattleApplication _application = null!;
    private BattleAccess _access = null!;

    internal void Register(IServiceCollection services)
    {
        services.AddShared<IBattleApplication>(_ => _application);
        services.AddShared(_ => new BattleShutdown(_access.RequestStop));
        services.TryAddShared(provider => new HttpGameServices(_access.Tokens, _access.Receiver,
            BattleSetup.Transfers(_application, provider.GetRequiredService<IReadOnlyDictionary<string, IRemoteServer>>())));
    }

    internal IBattleTransport Bind(WebApplication web, IBattleApplication application)
    {
        _web = web;
        _application = application;
        return this;
    }

    public async Task<IAsyncDisposable> OpenAsync(BattleAccess access, string[] arguments)
    {
        _access = access;
        HttpApplication.Map(_web);
        await _web.StartAsync();
        return this;
    }

    public ValueTask DisposeAsync() => new(_web.StopAsync());
}
