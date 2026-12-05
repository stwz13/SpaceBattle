using App;

namespace SpaceBattle.Lib;

public static class BattleState
{
    public static BattleProgress? ReadProgress() => Read<BattleProgress>("Battle.Progress");
    public static BattleOutcome? ReadOutcome() => Read<BattleOutcome>("Battle.Outcome");

    private static T? Read<T>(string key) where T : class =>
        TransactionScopeBindings.Inherited().Any(bindings => bindings.ContainsKey(key))
            ? Ioc.Resolve<Func<T?>>(key)() : null;
}
