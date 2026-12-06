using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins.LocalGames;

public sealed class LocalGamesHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        var local = configuration.GetSection("LocalGames");
        if (!local.GetValue<bool>("Enabled")) return;

        services.TryAddShared(_ => new LocalGameAccess(
            configuration.GetSection("PlayerTokenIssuance:GamesByPlayer").Get<Dictionary<string, string[]>>() ?? [],
            local.GetSection("Players").Get<string[]>() ?? []));
        services.TryAddShared<IPlayerGameAccess>(provider => provider.GetRequiredService<LocalGameAccess>());
        services.AddShared<IHttpRouteModule, LocalGameRoutes>();
    }
}
