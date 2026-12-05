using System.Text.Json;

namespace SpaceBattle.Lib;

internal sealed class BattleLimitsMechanic(BattleLimitsRule parameter, Func<BattleLimits?> defaults) : IGamePlugin
{
    private readonly BattleLimitsRule _parameter = parameter ?? throw new ArgumentNullException(nameof(parameter));
    private readonly Func<BattleLimits?> _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
    private static readonly GamePluginService<BattleTiming> Timing = GamePluginService<BattleTiming>.Declare("Plugins.BattleLimits.Timing");

    public void Configure(IGamePluginRegistration registration)
    {
        registration.RegisterService(Timing, Create);
        registration.RegisterMacroStep(BattleMechanicDependencies.BeforeMovementMacro, "Plugins.BattleLimits.ExpireProjectiles",
            (services, args) => new CallbackCommand(() =>
                services.Resolve<BattleTiming>(Timing.Key).ExpireProjectiles((IReadOnlyCollection<IGameItem>)args[0])));
        registration.RegisterMacroStep(BattleMechanicDependencies.ResolveDrawMacro, "Plugins.BattleLimits.RequestDraw",
            (services, _) => new CallbackCommand(() =>
            {
                if (services.Resolve<BattleTiming>(Timing.Key).RequestsDraw())
                    services.Resolve<ICommand>(BattleMechanicDependencies.Draw).Execute();
            }));
        registration.RegisterSnapshotSection(BattleLimitsRule.Parameter,
            services => services.Resolve<BattleTiming>(Timing.Key).Save(),
            (services, data) => services.Resolve<BattleTiming>(Timing.Key).Restore(data));
    }

    private BattleTiming Create(IGamePluginServices services)
    {
        var values = services.Resolve<IReadOnlyDictionary<string, JsonElement>>(RegisterIoCDependencyRuleCommand.RuleValuesDependency);
        var limits = values.TryGetValue(_parameter.Name, out var configured) ? _parameter.Decode(configured) : _defaults();
        return new BattleTiming(services.Resolve<IProjectileLifecycle>(BattleMechanicDependencies.ProjectileLifecycle),
            limits, services.Resolve<IBattleElapsed>(BattleMechanicDependencies.Clock.Key));
    }
}
