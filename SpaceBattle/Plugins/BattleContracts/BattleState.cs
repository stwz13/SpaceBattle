namespace SpaceBattle.Lib;

public static class BattleState
{
    public static BattleProgress? ReadProgress() => Read<BattleProgress>(BattleServices.CurrentProgress.Key);
    public static BattleOutcome? ReadOutcome() => Read<BattleOutcome>(BattleMechanicDependencies.Outcome.Key);

    private static T? Read<T>(string key) where T : class =>
        ScopeExecution.TryResolve<Func<T?>>(key, out var read) ? read() : null;
}
