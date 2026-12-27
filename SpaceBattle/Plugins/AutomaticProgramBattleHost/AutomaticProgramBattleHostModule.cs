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
        services.TryAddShared<IProgramOrderSessionFactory, ProgramOrderSessionFactory>();
        services.TryAddShared<IOrderSourceFactory, ProgramOrderSourceFactory>();
        services.TryAddShared<IAutomaticRosterPolicy, DuelRosterPolicy>();
        services.AddShared(provider => new ProgramSourcesRule(configuration.GetValue<bool>("PlayerPrograms:Automatic:Only"),
            provider.GetRequiredService<IAutomaticRosterPolicy>(), provider.GetServices<IRegisteredOrderSource>()));
        services.AddShared<IGameRuleParameter>(provider => provider.GetRequiredService<ProgramSourcesRule>());
        services.AddShared<IHttpMessageAdmission, RoundHttpAdmission>();
        services.AddShared<IGameRuleParameter>(provider =>
            new AutomaticProgramBattleRule(provider.GetRequiredService<IPlayerProgramStore>(),
                provider.GetRequiredService<IAutomaticRosterPolicy>()));
        services.AddShared(provider => GamePluginPackage.Prepare(AutomaticProgramBattleMechanic.Package,
        [
            new AutomaticProgramBattleMechanic(store => provider.GetRequiredService<IProgramOrderSessionFactory>().Open(store),
                provider.GetRequiredService<TimeProvider>(), interval,
                (message, error) => provider.GetRequiredService<ILogger<AutomaticProgramBattleHostModule>>()
                    .LogWarning(error, "{ProgramBattleMessage}", message),
                provider.GetRequiredService<AutomaticProgramBattlePresence>().MarkActivated,
                provider.GetRequiredService<IOrderSourceFactory>(), provider.GetRequiredService<IProgramOrderMapper>(),
                provider.GetRequiredService<ProgramSourcesRule>())
        ]));
        services.TryAddEnumerable(SharedServices.Describe<IHttpRouteModule, AutomaticProgramBattleHttpModule>());
    }
}
