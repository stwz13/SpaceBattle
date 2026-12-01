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
            services.TryAddSingleton(TimeProvider.System);
            services.TryAddSingleton<Func<BattleLimits?>>(_ => () =>
                context.Configuration.GetSection("Server:BattleLimits").Get<BattleLimits>() ??
                context.Configuration.GetSection("BattleLimitsDefaults").Get<BattleLimits>());
            services.AddSingleton<BattleLimitsRule>();
            services.AddSingleton<IGameRuleParameter>(provider => provider.GetRequiredService<BattleLimitsRule>());
            services.AddSingleton<IBattleRuleFactory, BattleLimitsFactory>();
        });
    }
}
