using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.FileProviders;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class LegacyBattleHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        BattleLimitsStartup.Configure(services, configuration);
        BattleHostComposition.Configure(services, configuration);
        StartingFleetComposition.Configure(services, configuration);
        services.TryAddShared(provider => GameObjectRuleSchema.Load(
            configuration["GameRules:ObjectSchema"] ?? GameObjectRuleSchema.DefaultPath,
            provider.GetServices<IGameObjectRuleValue>(), null, provider.GetRequiredService<IGameInputFacade>()));
        services.TryAddShared<IGameObjectRuleSchema>(provider => provider.GetRequiredService<GameObjectRuleSchema>());
        services.TryAddEnumerable(SharedServices.Describe<IActionConfigurationSource, DirectoryActionConfigurationSource>());
        services.AddShared(new FleetContextOrder("Refuel", "Source", ["Target"]));
        services.AddShared<Func<IGameRuleCompatibility>>(services => () => InstallCompatibility(services));
        services.AddShared<IReadOnlyList<GamePluginAction>>(services =>
            StockRuleActions.Describe(services.GetServices<IActionConfigurationSource>().SelectMany(source => source.Read())).ToArray());
        if (configuration is ConfigurationManager manager)
        {
            manager.Sources.Insert(0, new JsonConfigurationSource
            {
                Path = "LegacyBattle.defaults.json",
                FileProvider = new PhysicalFileProvider(AppContext.BaseDirectory)
            });
        }
        services.AddShared<IServerExtension, LegacyItemOptions>();
    }

    private static IGameRuleCompatibility InstallCompatibility(IServiceProvider services)
    {
        var simulation = services.GetRequiredService<BattleSimulationModule>();
        new RegisterIoCDependencyComputedVelocity().Execute();
        new RegisterIoCDependencyProjectileFactory().Execute();
        new RegisterIoCDependencyGeneratedStrategiesWithAdapters([typeof(MoveCommand).Assembly, typeof(RotateCommand).Assembly, typeof(ShootCommand).Assembly,
                typeof(DestroyIfDeadCommand).Assembly],
            [typeof(IRefuelTarget), typeof(IRefuelSource), typeof(IDamageTarget), typeof(IDamageSource)],
            ShootingDependencies.All.Append(MovementDependencies.ComputedVelocity)).Execute();
        new RegisterIoCDependencyRefuelContextCommand("Context.Refuel", "Target", "Source").Execute();
        new RegisterIoCDependencyDamageContextCommand("Context.ApplyDamage", "Target", "Source").Execute();
        new RegisterIoCDependencyContextCommand("Context.DestroyIfDead",
            GeneratedNames.CommandDependency(typeof(DestroyIfDeadCommand)), "Target").Execute();
        simulation.Configure();
        IoCRegistrar.Register(GamePluginDependencies.ActorAdmission.Key, _ =>
            (Action<IGameItem>)SpaceBattle.Plugins.DamagePlugin.ValidateActor);
        return new LegacyBattleRules(simulation, services.GetRequiredService<IReadOnlyList<GamePluginAction>>()
            .Select(action => action.Name).Concat(services.GetServices<FleetContextOrder>().Select(order => order.Action)));
    }

    private sealed class LegacyItemOptions : IServerExtension
    {
        public void Configure(ServerExtensionRegistration registration) => registration.AddOptions(options =>
            options.ItemKindDefinitionsPath ??= ItemKindDefinitions.DefaultPath);
    }
}
