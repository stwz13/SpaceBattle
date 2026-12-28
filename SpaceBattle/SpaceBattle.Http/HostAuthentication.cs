using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class HostAuthentication
{
    public static IPlayerTokenValidator Create(IServiceProvider services, BattleOptions options)
    {
        var factory = services.GetServices<Func<BattleOptions, IPlayerTokenValidator>>().SingleOrDefault()
            ?? throw new InvalidOperationException("The selected server profile has no player token validator.");
        return factory(options)
            ?? throw new InvalidOperationException("The configured factory returned no player token validator.");
    }
}
