using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

[assembly: HostingStartup(typeof(SpaceBattle.Http.AutomaticProgramBattleHostingStartup))]

namespace SpaceBattle.Http;

public sealed class AutomaticProgramBattleHostingStartup : IHostingStartup
{
    public void Configure(IWebHostBuilder builder) => builder.ConfigureServices((context, services) =>
    {
        var interval = context.Configuration.GetValue("PlayerPrograms:Automatic:TurnInterval", TimeSpan.FromSeconds(1));
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        services.TryAddShared<AutomaticProgramBattlePresence>();
        services.AddShared<IGameRuleParameter>(provider =>
            new AutomaticProgramBattleRule(provider.GetRequiredService<IPlayerProgramStore>(), store => new PlayerProgramService(store,
                provider.GetServices<IPlayerProgramLanguage>(), provider.GetRequiredService<IPlayerProgramGame>(),
                provider.GetRequiredService<IPlayerProgramLimits>(), provider.GetRequiredService<IProgramOrderReader>()),
                provider.GetRequiredService<TimeProvider>(), interval,
                (message, error) => provider.GetRequiredService<ILogger<AutomaticProgramBattleRule>>()
                    .LogWarning(error, "{ProgramBattleMessage}", message),
                provider.GetRequiredService<AutomaticProgramBattlePresence>().MarkActivated));
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, AutomaticProgramBattleHttpModule>());
    });
}
