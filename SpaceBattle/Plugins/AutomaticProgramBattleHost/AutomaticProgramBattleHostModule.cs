using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace SpaceBattle.Plugins;

public sealed class AutomaticProgramBattleHostModule : IHttpHostModule
{
    public void Configure(IServiceCollection services, IConfiguration configuration)
    {
        var interval = configuration.GetValue<TimeSpan?>("PlayerPrograms:Automatic:CleanupRetryInterval")
            ?? configuration.GetValue("PlayerPrograms:Automatic:TurnInterval", TimeSpan.FromSeconds(1));
        ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
        services.TryAddShared<AutomaticProgramBattlePresence>();
        services.TryAddShared<IOrderSourceFactory, ProgramOrderSourceFactory>();
        services.AddShared<IGameRuleParameter>(new ProgramSourcesRule(configuration.GetValue<bool>("PlayerPrograms:Automatic:Only")));
        services.AddShared<IHttpMessageAdmission, RoundHttpAdmission>();
        services.AddShared<IGameRuleParameter>(provider =>
            new AutomaticProgramBattleRule(provider.GetRequiredService<IPlayerProgramStore>()));
        services.AddShared(provider => GamePluginPackage.Prepare(AutomaticProgramBattleMechanic.Package,
        [
            new AutomaticProgramBattleMechanic(store => new SessionProgramOrderFlow(store,
                new PlayerProgramSessions(provider.GetRequiredService<IProgramSessionLimits>().ExecutionTimeout),
                provider.GetServices<IPlayerProgramLanguage>(), provider.GetRequiredService<IPlayerProgramGame>(),
                provider.GetRequiredService<IPlayerProgramLimits>(), provider.GetRequiredService<IProgramOrderReader>()),
                provider.GetRequiredService<TimeProvider>(), interval,
                (message, error) => provider.GetRequiredService<ILogger<AutomaticProgramBattleHostModule>>()
                    .LogWarning(error, "{ProgramBattleMessage}", message),
                provider.GetRequiredService<AutomaticProgramBattlePresence>().MarkActivated,
                provider.GetRequiredService<IOrderSourceFactory>())
        ]));
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, AutomaticProgramBattleHttpModule>());
    }
}
