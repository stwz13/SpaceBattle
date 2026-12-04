using Microsoft.Extensions.DependencyInjection.Extensions;
using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal static class BattleHostComposition
{
    public static void Configure(IServiceCollection services, IConfiguration configuration)
    {
        services.TryAddShared<IActiveBattleResultReader>(_ =>
            new ScopedBattleResultReader(BattleSimulationModule.ReadProgress, BattleSimulationModule.ReadOutcome));
        services.TryAddShared<IProjectileCollisionDetector, SegmentProjectileCollisionDetector>();
        services.TryAddShared<IProjectileHitOrder, SequentialProjectileHitOrder>();
        services.TryAddShared<IProjectileLifecycleFactory>(provider =>
            new ProjectileLifetimeFactory(provider.GetRequiredService<ServerOptions>().ProjectileMaxTicks));
        services.TryAddShared(_ => new BattleParticipantKinds(Array.AsReadOnly(
            configuration.GetSection("Server:BattleShipKinds").Get<string[]>() ?? ["Ship", "Tanker"])));
        services.TryAddShared<IBattleShipClassifier>(provider =>
            new BattleShipKindClassifier(provider.GetRequiredService<BattleParticipantKinds>().Names));
        services.TryAddEnumerable(SharedServices.Describe<IGameRuleParameter, ShipSpeedRule>());
        services.TryAddEnumerable(SharedServices.Describe<IGameRuleParameter, ProjectileSettingsRule>());
        services.TryAddShared<Func<IBattleProgressTracker, bool, IBattleExecutionProgress>>(
            _ => BattleSimulationModule.CreateExecutionProgress);
        services.TryAddShared(provider => new BattleSimulationModule(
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
