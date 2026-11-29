using App;

namespace SpaceBattle.Lib;

internal sealed class RegisterIoCDependencyBattleTiming(IBattleTimePolicy defaults, TimeProvider clock) : ICommand
{
    private readonly IBattleTimePolicy _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public void Execute()
    {
        IoCRegistrar.Register(BattleTimingDependencies.Policy, _ => _defaults);
        IoCRegistrar.Register(BattleTimingDependencies.Restored, _ => (Func<BattleTimingSnapshot?>)(() => null));
        IoCRegistrar.Register(BattleTimingDependencies.Create, args => args.Length == 0 ? Create()
            : throw new ArgumentException("Battle timing takes no arguments."));
    }

    private IBattleTiming Create()
    {
        var policy = Ioc.Resolve<IBattleTimePolicy>(BattleTimingDependencies.Policy);
        var restored = Ioc.Resolve<Func<BattleTimingSnapshot?>>(BattleTimingDependencies.Restored)();
        return new BattleTiming(new BattleClock(_clock, restored?.Elapsed ?? TimeSpan.Zero), policy,
            new ProjectileLifetime(policy.IsProjectileExpired, restored?.LaunchedAt));
    }
}
