using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class JwtValidationHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddEnumerable(SharedServices.Describe<IServerOptionsContributor, JwtOptionsContributor>());
        services.AddShared<IPlayerTokenValidatorFactory, JwtValidatorFactory>();
    }
}
