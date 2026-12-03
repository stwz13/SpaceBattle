using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class BattleHostComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddSingleton<IActiveBattleResultReader>(_ =>
            new ScopedBattleResultReader(BattleSimulationModule.ReadProgress, BattleSimulationModule.ReadOutcome));
        services.TryAddSingleton<IProjectileCollisionDetector, SegmentProjectileCollisionDetector>();
        services.TryAddSingleton<IProjectileHitOrder, SequentialProjectileHitOrder>();
        services.TryAddSingleton<IProjectileLifecycleFactory>(provider =>
            new ProjectileLifetimeFactory(provider.GetRequiredService<ServerOptions>().ProjectileMaxTicks));
        services.TryAddSingleton(_ => new BattleParticipantKinds(Array.AsReadOnly(
            configuration.GetSection("Server:BattleShipKinds").Get<string[]>() ?? ["Ship", "Tanker"])));
        services.TryAddSingleton<IBattleShipClassifier>(provider =>
            new BattleShipKindClassifier(provider.GetRequiredService<BattleParticipantKinds>().Names));
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameRuleParameter, ShipSpeedRule>());
        services.TryAddEnumerable(ServiceDescriptor.Singleton<IGameRuleParameter, ProjectileSettingsRule>());
        services.TryAddSingleton<Func<IBattleProgressTracker, bool, IBattleExecutionProgress>>(
            _ => BattleSimulationModule.CreateExecutionProgress);
        services.TryAddSingleton(provider => new BattleSimulationModule(
            provider.GetRequiredService<IBattleShipClassifier>(),
            provider.GetRequiredService<IProjectileCollisionDetector>(),
            provider.GetRequiredService<IProjectileLifecycleFactory>(),
            provider.GetServices<WorldMovementRule>(),
            provider.GetServices<Func<WorldCollisionFrame, ICommand>>(),
            provider.GetRequiredService<IProjectileHitOrder>(),
            provider.GetServices<IBattleRuleFactory>(), provider.GetService<TimeProvider>() ?? TimeProvider.System,
            provider.GetRequiredService<Func<IBattleProgressTracker, bool, IBattleExecutionProgress>>()));
    }
}
