using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static partial class GameRuleComposition
{
    public static void RegisterServices(IServiceCollection services, IConfiguration configuration)
    {
        var limits = (configuration.GetSection("GameRules:Limits").Get<GameRuleLimits>() ?? new GameRuleLimits()).Checked();
        services.TryAddShared<IGamePluginCatalog, EmptyPluginCatalog>();
        services.TryAddShared(provider => new GameRuleLibrary(provider.GetRequiredService<IGamePluginCatalog>(),
            limits, provider.GetServices<IGameRuleCheck>()));
        if (configuration["GameRules:ObjectSchema"] is { } schema)
        {
            services.TryAddShared(provider => GameRuleAdapterServices.LoadSchema(provider, schema));
            services.TryAddShared<IGameObjectRuleSchema>(provider => provider.GetRequiredService<GameObjectRuleSchema>());
        }
        services.TryAddShared(provider => new GameRuleParameterCatalog(
            provider.GetServices<IGameRuleParameter>().Concat(
                provider.GetServices<RegisterIoCDependencyRuleCommand>().Select(command => command.Parameter).OfType<IGameRuleParameter>()),
            provider.GetService<IGameObjectRuleSchema>()));
        services.TryAddShared<IGameRuleValidation>(provider => provider.GetRequiredService<GameRuleParameterCatalog>());
        services.TryAddShared<IGameRuleInstallation>(provider => provider.GetRequiredService<GameRuleParameterCatalog>());
    }

    public static void Install(IServiceProvider services)
    {
        new RegisterIoCDependencyCodeGeneration().Execute();
        var starter = Configure(services.GetServices<RegisterIoCDependencyRuleCommand>(),
            services.GetRequiredService<IGameRuleInstallation>(),
            services.GetServices<FleetContextOrder>(),
            services.GetServices<IActionConfigurationSource>().SelectMany(source => source.Read()),
            services.GetRequiredService<GameRuleLibrary>().Prepare);
        foreach (var binding in services.GetServices<IGameStartBinding>())
            binding.Bind((lobby, player, revision) => starter.Start(lobby, player, revision));
    }
}
