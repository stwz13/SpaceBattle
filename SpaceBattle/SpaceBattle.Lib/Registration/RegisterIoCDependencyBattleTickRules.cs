using System.Text.Json;
using System.Text.Json.Nodes;
using App;

namespace SpaceBattle.Lib;

public sealed class RegisterIoCDependencyBattleTickRules : ICommand
{
    internal const string Catalog = "Battle.TickRules.Catalog";
    internal const string Save = "Battle.TickRules.Save";
    private readonly JsonObject? _restored;

    internal RegisterIoCDependencyBattleTickRules(JsonObject? restored) => _restored = restored;

    public void Execute()
    {
        var rules = new BattleTickRuleCatalog(_restored);
        IoCRegistrar.Register(Catalog, _ => rules);
    }

    internal static void ValidateRestoredRules() => Ioc.Resolve<BattleTickRuleCatalog>(Catalog).ValidateRestoredRules();

    internal static BattleTickRules Bind(BattleTickRuleContext context, IBattleTiming timing)
    {
        var rules = Ioc.Resolve<BattleTickRuleCatalog>(Catalog).Create(context);
        IoCRegistrar.Register(Save, _ => (Func<JsonObject?>)(() => BattleTickRuleCatalog.Save(rules)));
        return new BattleTickRules(rules.Values.Select(entry => entry.Rule),
            () => timing is IBattleElapsed elapsed ? elapsed.Elapsed : timing.Save().Elapsed);
    }

    public static void Add<TRule, TState>(string name, Func<BattleTickRuleContext, TState?, TRule> create,
        Func<TRule, TState> save) where TRule : IBattleTickRule where TState : class
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(create);
        ArgumentNullException.ThrowIfNull(save);
        Ioc.Resolve<BattleTickRuleCatalog>(Catalog).Register(name, (context, state) =>
        {
            var rule = create(context, state?.Deserialize<TState>());
            return new BattleTickRuleCatalog.RuleEntry(rule, () => JsonSerializer.SerializeToNode(save(rule)));
        });
    }
}
