using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class AutopilotComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton(provider =>
        {
            var interval = configuration.GetValue("PlayerPrograms:Autopilot:Interval", TimeSpan.FromSeconds(2));
            ArgumentOutOfRangeException.ThrowIfLessThanOrEqual(interval, TimeSpan.Zero);
            return new AutopilotSchedule(provider.GetService<TimeProvider>() ?? TimeProvider.System, interval);
        });
        services.TryAddSingleton(provider => new AutopilotBattles(provider.GetRequiredService<IServerApplication>(),
            provider.GetService<IBattleObservationReader>()));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IHttpRouteModule, AutopilotRoutes>());
        services.AddHostedService(provider => new AutopilotWorker(provider.GetRequiredService<AutopilotSchedule>(),
            () => (provider.GetRequiredService<AutopilotBattles>(), provider.GetRequiredService<IProgramOrderFlow>(),
                provider.GetRequiredService<IPlayerProgramGame>()),
            provider.GetRequiredService<ILogger<AutopilotWorker>>()));
    }
}
