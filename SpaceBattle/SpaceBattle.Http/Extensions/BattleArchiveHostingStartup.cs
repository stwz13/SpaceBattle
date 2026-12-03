using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

[assembly: HostingStartup(typeof(SpaceBattle.Http.BattleArchiveHostingStartup))]

namespace SpaceBattle.Http;

public sealed class BattleArchiveHostingStartup : IHostingStartup
{
    public void Configure(IWebHostBuilder builder) => builder.ConfigureServices(services =>
    {
        services.TryAddSingleton(provider =>
        {
            var options = provider.GetRequiredService<ServerOptions>();
            var archive = provider.GetService<IBattleResultStore>() ??
                BattleArchiveConfiguration.Open(options.SnapshotPath, options.ModuleSettings?.Read<string>("BattleResultsPath"));
            return new BattleArchiveAccess(archive);
        });
        services.AddSingleton<IServerExtension>(provider => new RegisterIoCDependencyBattleCompletion(
            provider.GetRequiredService<BattleArchiveAccess>().Store, provider.GetRequiredService<GameRuleRooms>().Forget));
        services.TryAddSingleton<IHttpBattleResultQuery>(provider => new BattleOutcomeQuery(
            provider.GetRequiredService<BattleArchiveAccess>().Store, provider.GetRequiredService<IActiveBattleResultReader>()));
    });
}
