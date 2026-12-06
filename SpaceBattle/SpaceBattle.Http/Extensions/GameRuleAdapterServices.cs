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
            return LoadSchema(provider, configuration["GameRules:ObjectSchema"] ?? GameObjectRuleSchema.DefaultPath);
        }));
        return services;
    }

    internal static GameObjectRuleSchema LoadSchema(IServiceProvider provider, string path)
    {
        var views = provider.GetServices<GameRuleSchemaView>().Select(view => view.Type)
            .Concat(provider.GetServices<RegisterIoCDependencyGameRuleAdapter>()
                .Where(adapter => adapter.IsGenerated).Select(adapter => adapter.View));
        return GameObjectRuleSchema.Load(path, provider.GetServices<IGameObjectRuleValue>(), views,
            provider.GetService<IGameInputFacade>() ?? GameInputFacade.Default);
    }
}

public sealed record GameRuleSchemaView(Type Type);
