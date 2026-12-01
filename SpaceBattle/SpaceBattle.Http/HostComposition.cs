using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public static class HostComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        PeerTransferComposition.Configure(services, configuration);
        services.TryAddSingleton(_ => configuration.GetSection("Server").Get<ServerOptions>() ?? new ServerOptions());
        PlayerTokenComposition.Configure(services, configuration);
        services.TryAddSingleton<GameRuleRooms>();
        PlayerProgramComposition.Configure(services, configuration);
        services.TryAddSingleton<IProjectileCollisionDetector, SegmentProjectileCollisionDetector>();
        services.TryAddSingleton<IProjectileHitOrder, SequentialProjectileHitOrder>();
        services.TryAddSingleton<IBattleShipClassifier>(_ => new BattleShipKindClassifier(
            configuration.GetSection("Server:BattleShipKinds").Get<string[]>() ?? ["Ship", "Tanker"]));
        services.TryAddSingleton(provider => new BattleSimulationModule(
            provider.GetRequiredService<IBattleShipClassifier>(),
            provider.GetRequiredService<IProjectileCollisionDetector>(),
            provider.GetRequiredService<ServerOptions>().ProjectileMaxTicks,
            provider.GetServices<WorldMovementRule>(),
            provider.GetServices<Func<WorldCollisionFrame, ICommand>>(),
            provider.GetRequiredService<IProjectileHitOrder>(),
            provider.GetServices<IBattleRuleFactory>()));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameRuleParameter, ShipSpeedRule>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameRuleParameter, ProjectileSettingsRule>());
        services.TryAddSingleton(_ => StartingFleetCatalog.Load(configuration["GameRules:FleetCatalog"] ?? StartingFleetCatalog.DefaultPath,
            configuration.GetSection("Server:BattleShipKinds").Get<string[]>() ?? ["Ship", "Tanker"]));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameRuleParameter, StartingFleetParameter>());
        services.TryAddSingleton(provider => GameObjectRuleSchema.Load(
            configuration["GameRules:ObjectSchema"] ?? GameObjectRuleSchema.DefaultPath,
            provider.GetServices<IGameObjectRuleValue>()));
        services.TryAddSingleton(provider => new GameRuleParameterCatalog(
            provider.GetServices<IGameRuleParameter>().Concat(
                provider.GetServices<RegisterIoCDependencyRuleCommand>().Select(command => command.Parameter).OfType<IGameRuleParameter>()),
            provider.GetRequiredService<GameObjectRuleSchema>()));
        services.TryAddSingleton<IGameRuleRooms>(provider => provider.GetRequiredService<GameRuleRooms>());
        services.TryAddSingleton(provider =>
        {
            var options = provider.GetRequiredService<ServerOptions>();
            var paths = configuration.GetSection("Server:CommandPlugins").Get<string[]>() ?? [];
            var plugins = CommandPluginLoader.Load(paths, options);
            return ServerComposition.Create(options,
                configureCommands: () =>
                {
                    provider.GetRequiredService<GameRuleRooms>().Bind(
                        GameRuleComposition.Configure(provider.GetServices<RegisterIoCDependencyRuleCommand>(),
                            provider.GetRequiredService<GameRuleParameterCatalog>(), provider.GetServices<FleetContextOrder>(),
                            provider.GetRequiredService<BattleSimulationModule>()));
                    new RegisterIoCDependencyCommandPlugins(plugins, options.CommandTargets).Execute();
                },
                log: new ApplicationLog(provider.GetRequiredService<ILogger<ApplicationLog>>()));
        });
        services.TryAddSingleton<IServerApplication>(provider => provider.GetRequiredService<ServerApplication>());
        services.TryAddSingleton<IReadOnlyDictionary<string, IRemoteServer>>(_ => new Dictionary<string, IRemoteServer>());
        services.TryAddSingleton(provider =>
        {
            var application = provider.GetRequiredService<IServerApplication>();
            var targets = provider.GetRequiredService<IReadOnlyDictionary<string, IRemoteServer>>();
            return new HttpGameServices(application.Tokens, application.Receiver,
                (id, destination) => targets.TryGetValue(destination, out var target)
                    ? application.Runtime.Transfer(id, target) : throw new KeyNotFoundException("Unknown destination."));
        });
        services.AddHostedService<ServerLifetime>();
        PeerTransferComposition.AddExpiryService(services);
    }
}

public sealed class ApplicationLog(ILogger<ApplicationLog> logger) : ILog
{
    public void Write(string gameId, Exception error, ErrorAction action, int attempt) =>
        logger.LogError(error, "Game {GameId}: {ErrorAction}, attempt {Attempt}", gameId, action, attempt);
}

public sealed class ServerLifetime(IServerApplication application) : IHostedService
{
    public Task StartAsync(CancellationToken cancellationToken) => application.Start();
    public Task StopAsync(CancellationToken cancellationToken) => application.Stop().WaitAsync(cancellationToken);
}
