using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class BattlePresentationHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddShared(provider =>
        {
            var options = provider.GetRequiredService<BattleOptions>();
            return new BattleArchiveAccess(provider.GetService<IBattleResultStore>() ??
                BattleArchiveConfiguration.Open(options.Snapshots.SnapshotPath, options.ModuleSettings?.Read<string>("BattleResultsPath")));
        });
        services.AddShared<IBattleExtension>(provider => new RegisterIoCDependencyBattleCompletion(
            provider.GetRequiredService<BattleArchiveAccess>().Store, id => provider.GetService<IGameRoomCleanup>()?.Forget(id)));
        services.TryAddShared<IHttpGameProjectionFallback>(provider =>
            new BattleArchiveProjection(provider.GetRequiredService<BattleArchiveAccess>().Store));
    }
}
