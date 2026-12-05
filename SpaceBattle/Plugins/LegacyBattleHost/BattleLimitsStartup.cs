using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class BattleLimitsStartup
{
    internal static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        using var defaults = new ConfigurationManager();
        defaults.AddJsonFile(Path.Combine(AppContext.BaseDirectory, "BattleLimits.defaults.json"), optional: false);
        var limits = defaults.GetSection("BattleLimitsDefaults").Get<BattleLimits>();
        services.TryAddShared(TimeProvider.System);
        services.TryAddShared<Func<BattleLimits?>>(_ => () =>
            configuration.GetSection("Server:BattleLimits").Get<BattleLimits>() ?? limits);
        services.AddShared<BattleLimitsRule>();
        services.AddShared<IGameRuleParameter>(provider => provider.GetRequiredService<BattleLimitsRule>());
        services.AddShared<IGamePlugin, BattleLimitsMechanic>();
    }
}
