using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class ServerHostComposition
{
    // Standalone test host. UniversalHost supplies the running application through the endpoint.
    public static void Configure(IServiceCollection services)
    {
        services.TryAddShared(provider => Read(provider).Create(provider.GetRequiredService<IExecutionRegistration>()));
        services.TryAddShared<IBattleApplication>(provider => provider.GetRequiredService<BattleApplication>());
        services.TryAddShared(provider =>
        {
            var application = provider.GetRequiredService<IBattleApplication>();
            var targets = provider.GetRequiredService<IReadOnlyDictionary<string, IRemoteServer>>();
            return new HttpGameServices(application.Tokens, application.Receiver, BattleSetup.Transfers(application, targets));
        });
        services.AddHostedService<ServerLifetime>();
    }

    internal static BattleSetup Read(IServiceProvider services) =>
        new(services.GetRequiredService<BattleOptions>(), services.GetServices<IBattleExtension>(),
            services.GetRequiredService<IGameInputFacade>(), settings => HostAuthentication.Create(services, settings))
        {
            Snapshots = services.GetService<ISnapshotStore>(),
            ConfigureCommands = () => GameRuleComposition.Install(services),
            Log = new ApplicationLog(services.GetRequiredService<ILogger<ApplicationLog>>()),
            Writer = services.GetService<IGameSnapshotFormatWriter>()
        };
}
