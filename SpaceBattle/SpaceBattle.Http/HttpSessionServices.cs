using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class HttpSessionServices
{
    private sealed record Session(IBattleApplication Application, BattleAccess Access);
    private Session? _session;
    private Session Current => _session ?? throw new InvalidOperationException("The battle session has not started.");

    public void Register(IServiceCollection services)
    {
        services.AddShared<IBattleApplication>(_ => Current.Application);
        services.AddShared(_ => new BattleShutdown(Current.Access.RequestStop));
        services.TryAddShared(provider => new HttpGameServices(Current.Access.Tokens, Current.Access.Receiver,
            BattleSetup.Transfers(Current.Application, provider.GetRequiredService<IReadOnlyDictionary<string, IRemoteServer>>())));
    }

    public IBattleTransport Endpoint(WebApplication web, IBattleApplication application) =>
        new HttpBattleEndpoint(web, access => _session = new Session(application, access));
}
