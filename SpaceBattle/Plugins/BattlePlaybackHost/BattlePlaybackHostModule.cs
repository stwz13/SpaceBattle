using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins.BattlePlayback;

public sealed class BattlePlaybackHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.AddShared<BattleHistory>();
        services.AddShared<BattleEventStream>();
        services.AddShared(provider => GamePluginPackage.Prepare(BattleRecordingPlugin.Package,
            [new BattleRecordingPlugin(provider.GetRequiredService<BattleHistory>(), provider.GetRequiredService<BattleEventStream>())]));
        services.AddShared<IHttpRouteModule, BattlePlaybackRoutes>();
    }
}
