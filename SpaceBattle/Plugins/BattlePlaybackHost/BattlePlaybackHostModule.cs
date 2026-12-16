using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins.BattlePlayback;

public sealed class BattlePlaybackHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.AddShared<BattleHistory>();
        services.AddShared<BattleEventStream>();
        if (configuration.GetValue<bool>("Server:BattleEvents:Metrics"))
        {
            services.AddShared<BattleEventMetrics>();
            services.AddShared<IBattleObserver>(provider => provider.GetRequiredService<BattleEventMetrics>());
        }
        services.AddShared(provider => GamePluginPackage.Prepare("battle-events-v1",
            [new BattleAbortPlugin(), new BattleEventsPlugin(provider.GetRequiredService<BattleEventStream>())]));
        services.AddShared(provider => GamePluginPackage.Prepare(BattleRecordingPlugin.Package,
            [new BattleAbortPlugin(), new BattleRecordingPlugin(provider.GetRequiredService<BattleHistory>()),
                new BattleEventsPlugin(provider.GetRequiredService<BattleEventStream>())]));
        services.AddShared<IHttpRouteModule, BattlePlaybackRoutes>();
    }
}
