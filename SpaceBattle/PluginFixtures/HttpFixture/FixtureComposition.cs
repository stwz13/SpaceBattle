using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public static class FixtureComposition
{
    // Standalone test host. UniversalHost supplies the running application through the endpoint.
    public static void Configure(IServiceCollection services, IConfiguration configuration) =>
        HostComposition.Configure(services, configuration, Register);

    public static void Register(IServiceCollection services)
    {
        services.TryAddShared(provider => BattleSetupReader.Read(provider).Create(provider.GetRequiredService<IExecutionRegistration>()));
        services.TryAddShared<IBattleApplication>(provider => provider.GetRequiredService<BattleApplication>());
        services.TryAddShared(provider =>
        {
            var application = provider.GetRequiredService<IBattleApplication>();
            var targets = provider.GetRequiredService<IReadOnlyDictionary<string, IRemoteServer>>();
            return new HttpGameServices(application.Tokens, application.Receiver, BattleSetup.Transfers(application, targets));
        });
        services.AddHostedService<ServerLifetime>();
    }
}
