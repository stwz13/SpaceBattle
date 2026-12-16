using Microsoft.Extensions.DependencyInjection.Extensions;

namespace SpaceBattle.Http;

public sealed class PlayerTokenHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        PlayerTokenComposition.Configure(services, configuration);
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, PlayerTokenEndpoints>());
    }
}
