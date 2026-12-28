using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public static class BattleSetupReader
{
    public static BattleSetup Read(IServiceProvider services) =>
        new(services.GetRequiredService<BattleOptions>(), services.GetServices<IBattleExtension>(),
            services.GetRequiredService<IGameInputFacade>(), settings => HostAuthentication.Create(services, settings))
        {
            Snapshots = services.GetService<ISnapshotStore>(),
            ConfigureCommands = () => GameRuleComposition.Install(services),
            Log = new ApplicationLog(services.GetRequiredService<ILogger<ApplicationLog>>()),
            Writer = services.GetService<IGameSnapshotFormatWriter>()
        };
}
