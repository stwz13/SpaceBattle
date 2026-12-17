using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class PlayerTokenComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddEnumerable(SharedServices.Describe<IServerOptionsContributor, JwtOptionsContributor>());
        var settings = configuration.GetSection("PlayerTokenIssuance");
        services.TryAddShared<IPlayerCredentialVerifier>(_ => new ConfiguredPlayerCredentialVerifier(
            settings.GetSection("Accounts").Get<Dictionary<string, PlayerAccountOptions>>() ?? []));
        services.TryAddShared<IPlayerGameAccess>(_ => new ConfiguredPlayerGameAccess(
            settings.GetSection("GamesByPlayer").Get<Dictionary<string, string[]>>() ?? []));
        services.TryAddShared(TimeProvider.System);
        services.TryAddShared<IPlayerTokenIssuer>(provider =>
        {
            var options = provider.GetRequiredService<ServerOptions>();
            return new JwtPlayerTokenIssuer(options.JwtIssuer, options.JwtAudience, options.JwtSecret,
                provider.GetRequiredService<TimeProvider>(), settings.GetValue<TimeSpan?>("Lifetime"));
        });
        services.TryAddShared<PlayerTokenService>();
    }
}
