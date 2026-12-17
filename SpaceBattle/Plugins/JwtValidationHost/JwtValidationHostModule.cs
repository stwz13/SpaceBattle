using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public sealed class JwtValidationHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration) =>
        services.AddShared<IPlayerTokenValidatorFactory, JwtValidatorFactory>();
}
