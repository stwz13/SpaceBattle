using App;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public sealed class BattleLimitsFactory(BattleLimitsRule parameter, Func<BattleLimits?> defaults,
    TimeProvider clock) : IBattleRuleFactory
{
    private readonly BattleLimitsRule _parameter = parameter ?? throw new ArgumentNullException(nameof(parameter));
    private readonly Func<BattleLimits?> _defaults = defaults ?? throw new ArgumentNullException(nameof(defaults));
    private readonly TimeProvider _clock = clock ?? throw new ArgumentNullException(nameof(clock));

    public string Name => BattleLimitsRule.Parameter;

    public BattleRuleHooks Create(BattleRuleContext context, JsonNode? restored)
    {
        ArgumentNullException.ThrowIfNull(context);
        var values = Ioc.Resolve<IReadOnlyDictionary<string, JsonElement>>(RegisterIoCDependencyRuleCommand.RuleValuesDependency);
        var limits = values.TryGetValue(_parameter.Name, out var configured) ? _parameter.Decode(configured) : _defaults();
        if (limits is null)
            return new BattleRuleHooks();

        var state = restored?.Deserialize<BattleTimingSnapshot>();
        var launches = state is null ? new Dictionary<string, TimeSpan>(StringComparer.Ordinal)
            : new Dictionary<string, TimeSpan>(state.LaunchedAt, StringComparer.Ordinal);
        var clock = new BattleClock(_clock, state?.Elapsed ?? TimeSpan.Zero);
        IoCRegistrar.Register(RegisterIoCDependencyBattleTickRules.SharedClock, _ => (Func<IBattleElapsed?>)(() => clock));
        return new BattleTiming(context, limits, clock, launches).Hooks();
    }
}
