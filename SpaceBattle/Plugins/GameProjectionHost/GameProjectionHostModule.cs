using Microsoft.Extensions.DependencyInjection.Extensions;

namespace SpaceBattle.Http;

public sealed class GameProjectionHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration) =>
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, GameProjectionEndpoints>());
}
