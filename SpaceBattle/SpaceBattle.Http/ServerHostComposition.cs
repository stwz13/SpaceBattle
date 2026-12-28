using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class ServerHostComposition
{
    public static void Configure(IServiceCollection services)
    {
        services.TryAddShared(provider => CreateApplication(provider));
        services.TryAddShared<IBattleApplication>(provider => provider.GetRequiredService<BattleApplication>());
        services.TryAddShared<IReadOnlyDictionary<string, IRemoteServer>>(_ => new Dictionary<string, IRemoteServer>());
        services.TryAddShared(provider =>
        {
            var application = provider.GetRequiredService<IBattleApplication>();
            var targets = provider.GetRequiredService<IReadOnlyDictionary<string, IRemoteServer>>();
            return new HttpGameServices(application.Tokens, application.Receiver,
                (id, destination) => targets.TryGetValue(destination, out var target)
                    ? application.Runtime.Transfer(id, target) : throw new KeyNotFoundException("Unknown destination."));
        });
        services.AddHostedService<ServerLifetime>();
    }

    private static BattleApplication CreateApplication(IServiceProvider services)
    {
        var options = services.GetRequiredService<ServerOptions>();
        return BattleComposition.Create(services.GetRequiredService<IExecutionRegistration>(), options,
            snapshots: services.GetService<ISnapshotStore>(),
            configureCommands: () => GameRuleComposition.Install(services),
            log: new ApplicationLog(services.GetRequiredService<ILogger<ApplicationLog>>()),
            modules: services.GetServices<IServerExtension>(),
            input: services.GetRequiredService<IGameInputFacade>(),
            snapshotWriter: services.GetService<IGameSnapshotFormatWriter>(),
            defaultValidator: settings => HostAuthentication.Create(services, settings));
    }
}
