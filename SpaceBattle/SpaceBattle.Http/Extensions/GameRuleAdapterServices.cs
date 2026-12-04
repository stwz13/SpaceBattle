using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public static class GameRuleAdapterServices
{
    public static IServiceCollection AddGameRuleAdapter(this IServiceCollection services,
        RegisterIoCDependencyGameRuleAdapter registration)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(registration);
        services.AddShared(registration);
        services.TryAddEnumerable(SharedServices.Describe<IServerExtension, GameRuleAdapterModule>());
        services.Replace(SharedServices.Describe(provider =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            return GameObjectRuleSchema.Load(configuration["GameRules:ObjectSchema"] ?? GameObjectRuleSchema.DefaultPath,
                provider.GetServices<IGameObjectRuleValue>(), provider.GetServices<RegisterIoCDependencyGameRuleAdapter>()
                    .Where(adapter => adapter.IsGenerated).Select(adapter => adapter.View),
                provider.GetService<IGameInputFacade>() ?? GameInputFacade.Default);
        }));
        return services;
    }
}
