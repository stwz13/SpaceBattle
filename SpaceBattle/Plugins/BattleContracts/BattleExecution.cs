namespace SpaceBattle.Lib;

internal static class BattleExecution
{
    internal const string Policy = "Battle.Execution.Policy";

    internal static IBattleExecutionPolicy Current() =>
        ScopeExecution.TryResolve<IBattleExecutionPolicy>(Policy, out var policy) ? policy : new StandardBattleExecution();
}
