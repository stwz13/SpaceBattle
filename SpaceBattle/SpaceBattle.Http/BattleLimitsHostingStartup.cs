using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

[assembly: HostingStartup(typeof(SpaceBattle.Http.BattleLimitsHostingStartup))]

namespace SpaceBattle.Http;

public sealed class BattleLimitsHostingStartup : IHostingStartup
{
    public void Configure(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, configuration) => configuration.AddJsonFile("BattleLimits.defaults.json", optional: false));
        builder.ConfigureServices((context, services) =>
        {
            services.TryAddShared(TimeProvider.System);
            services.TryAddShared<Func<BattleLimits?>>(_ => () =>
                context.Configuration.GetSection("Server:BattleLimits").Get<BattleLimits>() ??
                context.Configuration.GetSection("BattleLimitsDefaults").Get<BattleLimits>());
            services.AddShared<BattleLimitsRule>();
            services.AddShared<IGameRuleParameter>(provider => provider.GetRequiredService<BattleLimitsRule>());
            services.AddShared<IBattleRuleFactory, BattleLimitsFactory>();
        });
    }
}
