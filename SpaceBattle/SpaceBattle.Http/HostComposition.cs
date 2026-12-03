using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public static class HostComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHttpRouteModule, WebClientRoutes>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHttpRouteModule, PlayerPluginEndpoints>());
        services.TryAddSingleton(_ => configuration.GetSection("Dashboard").Get<DashboardOptions>() ?? new DashboardOptions());
        services.TryAddSingleton<DashboardMetrics>();
        services.TryAddSingleton<DashboardLoadLab>();
        services.AddHostedService(provider => provider.GetRequiredService<DashboardLoadLab>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IServerExtension, DashboardRuntimeExtension>());
        services.AddHostedService<DashboardSampler>();
        PeerTransferComposition.Configure(services, configuration);
        services.TryAddSingleton(_ => ServerConfigurationOptions.Read(configuration.GetSection("Server")));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameInputFormatReader, JsonGameInputReader>());
        services.TryAddSingleton<IGameInputFacade, GameInputFacade>();
        services.TryAddSingleton<IActiveBattleResultReader>(_ =>
            new ScopedBattleResultReader(BattleSimulationModule.ReadProgress, BattleSimulationModule.ReadOutcome));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IActionConfigurationSource, DirectoryActionConfigurationSource>());
        PlayerTokenComposition.Configure(services, configuration);
        PlayerProgramComposition.Configure(services, configuration);
        services.TryAddSingleton<IProjectileCollisionDetector, SegmentProjectileCollisionDetector>();
        services.TryAddSingleton<IProjectileHitOrder, SequentialProjectileHitOrder>();
        services.TryAddSingleton<IProjectileLifecycleFactory>(provider =>
            new ProjectileLifetimeFactory(provider.GetRequiredService<ServerOptions>().ProjectileMaxTicks));
        services.TryAddSingleton<IBattleShipClassifier>(_ => new BattleShipKindClassifier(
            configuration.GetSection("Server:BattleShipKinds").Get<string[]>() ?? ["Ship", "Tanker"]));
        services.TryAddSingleton<Func<IBattleProgressTracker, bool, IBattleExecutionProgress>>(
            _ => BattleSimulationModule.CreateExecutionProgress);
        services.TryAddSingleton(provider => new BattleSimulationModule(
            provider.GetRequiredService<IBattleShipClassifier>(),
            provider.GetRequiredService<IProjectileCollisionDetector>(),
            provider.GetRequiredService<IProjectileLifecycleFactory>(),
            provider.GetServices<WorldMovementRule>(),
            provider.GetServices<Func<WorldCollisionFrame, ICommand>>(),
            provider.GetRequiredService<IProjectileHitOrder>(),
            provider.GetServices<IBattleRuleFactory>(), provider.GetService<TimeProvider>() ?? TimeProvider.System,
            provider.GetRequiredService<Func<IBattleProgressTracker, bool, IBattleExecutionProgress>>()));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameRuleParameter, ShipSpeedRule>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameRuleParameter, ProjectileSettingsRule>());
        services.TryAddSingleton(provider => StartingFleetCatalog.Load(configuration["GameRules:FleetCatalog"] ?? StartingFleetCatalog.DefaultPath,
            configuration.GetSection("Server:BattleShipKinds").Get<string[]>() ?? ["Ship", "Tanker"],
            provider.GetRequiredService<IGameInputFacade>(), provider.GetServices<IStartingFleetValueType>()));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameRuleParameter, StartingFleetParameter>());
        services.TryAddSingleton(provider => GameObjectRuleSchema.Load(
            configuration["GameRules:ObjectSchema"] ?? GameObjectRuleSchema.DefaultPath,
            provider.GetServices<IGameObjectRuleValue>(), null, provider.GetRequiredService<IGameInputFacade>()));
        services.TryAddSingleton<IGameObjectRuleSchema>(provider => provider.GetRequiredService<GameObjectRuleSchema>());
        services.TryAddSingleton(provider => new GameRuleParameterCatalog(
            provider.GetServices<IGameRuleParameter>().Concat(
                provider.GetServices<RegisterIoCDependencyRuleCommand>().Select(command => command.Parameter).OfType<IGameRuleParameter>()),
            provider.GetRequiredService<IGameObjectRuleSchema>()));
        services.TryAddSingleton<IGameRuleValidation>(provider => provider.GetRequiredService<GameRuleParameterCatalog>());
        services.TryAddSingleton<IGameRuleInstallation>(provider => provider.GetRequiredService<GameRuleParameterCatalog>());
        services.TryAddSingleton<Func<string, IEnumerable<string>, IGameRulesRoom>>(provider =>
        {
            var validation = provider.GetRequiredService<IGameRuleValidation>();
            return (id, participants) => new GameRulesLobby(id, participants, validation);
        });
        services.TryAddSingleton(provider => new GameRuleRooms(
            provider.GetRequiredService<Func<string, IEnumerable<string>, IGameRulesRoom>>()));
        services.TryAddSingleton<IGameRuleRooms>(provider => provider.GetRequiredService<GameRuleRooms>());
        services.TryAddSingleton<IReadOnlyDictionary<string, ICommandPlugin>>(provider => CommandPluginLoader.Load(
            configuration.GetSection("Server:CommandPlugins").Get<string[]>() ?? [], provider.GetRequiredService<ServerOptions>()));
        services.TryAddSingleton(provider =>
        {
            var options = provider.GetRequiredService<ServerOptions>();
            var plugins = provider.GetRequiredService<IReadOnlyDictionary<string, ICommandPlugin>>();
            return ServerComposition.Create(options,
                snapshots: provider.GetService<ISnapshotStore>(),
                configureCommands: () =>
                {
                    var starter = GameRuleComposition.Configure(provider.GetServices<RegisterIoCDependencyRuleCommand>(),
                        provider.GetRequiredService<IGameRuleInstallation>(), provider.GetServices<FleetContextOrder>(),
                        provider.GetRequiredService<BattleSimulationModule>(),
                        provider.GetServices<IActionConfigurationSource>().SelectMany(source => source.Read()));
                    provider.GetRequiredService<GameRuleRooms>().Bind((lobby, player, revision) => starter.Start(lobby, player, revision));
                    new RegisterIoCDependencyCommandPlugins(plugins, options.CommandTargets).Execute();
                },
                log: new ApplicationLog(provider.GetRequiredService<ILogger<ApplicationLog>>()),
                modules: provider.GetServices<IServerExtension>(),
                input: provider.GetRequiredService<IGameInputFacade>(),
                snapshotWriter: provider.GetService<IGameSnapshotFormatWriter>());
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
