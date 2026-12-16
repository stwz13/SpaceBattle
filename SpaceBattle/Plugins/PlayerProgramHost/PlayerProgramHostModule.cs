using Microsoft.Extensions.DependencyInjection.Extensions;

namespace SpaceBattle.Http;

public sealed class PlayerProgramHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        PlayerProgramComposition.Configure(services, configuration);
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, PlayerProgramEndpoints>());
    }
}
