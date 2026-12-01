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
        services.AddSingleton(registration);
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IServerExtension, GameRuleAdapterModule>());
        services.Replace(ServiceDescriptor.Singleton(provider =>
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
