using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class HostAuthentication
{
    public static IPlayerTokenValidator Create(IServiceProvider services, ServerOptions options)
    {
        var factory = services.GetServices<IPlayerTokenValidatorFactory>().SingleOrDefault()
            ?? throw new InvalidOperationException("The selected server profile has no player token validator.");
        return factory.Create(options.JwtIssuer, options.JwtAudience, options.JwtSecret)
            ?? throw new InvalidOperationException("The configured factory returned no player token validator.");
    }
}
