using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class PlayerTokenComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        var settings = configuration.GetSection("PlayerTokenIssuance");
        services.TryAddShared<IPlayerCredentialVerifier>(_ => new ConfiguredPlayerCredentialVerifier(
            settings.GetSection("Accounts").Get<Dictionary<string, PlayerAccountOptions>>() ?? []));
        services.TryAddShared<IPlayerGameAccess>(_ => new ConfiguredPlayerGameAccess(
            settings.GetSection("GamesByPlayer").Get<Dictionary<string, string[]>>() ?? []));
        services.TryAddShared(TimeProvider.System);
        services.TryAddShared<IPlayerTokenIssuer>(provider =>
        {
            var options = provider.GetRequiredService<ServerOptions>();
            var jwt = JwtOptions.Read(options);
            return new JwtPlayerTokenIssuer(jwt.Issuer, jwt.Audience, jwt.Secret,
                provider.GetRequiredService<TimeProvider>(), settings.GetValue<TimeSpan?>("Lifetime"));
        });
        services.TryAddShared<PlayerTokenService>();
    }
}
