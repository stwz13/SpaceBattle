using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class JwtValidationHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddEnumerable(SharedServices.Describe<IServerOptionsContributor, JwtOptionsContributor>());
        services.AddShared<IPlayerTokenValidatorFactory, JwtValidatorFactory>();
        services.AddShared<Func<ServerOptions, IPlayerTokenValidator>>(provider =>
            options => JwtServerComposition.CreateValidator(provider.GetServices<IPlayerTokenValidatorFactory>().Single(), options));
    }
}
