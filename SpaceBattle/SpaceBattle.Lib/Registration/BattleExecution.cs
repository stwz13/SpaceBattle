namespace SpaceBattle.Lib;

internal static class BattleExecution
{
    internal const string Policy = "Battle.Execution.Policy";
    internal const string Outcome = "Battle.Outcome";
    internal const string RestoredFailure = "Battle.RestoredFailure";

    internal static void Register(Func<IBattleExecutionPolicy> policy) => IoCRegistrar.Register(Policy, _ => policy());
}
