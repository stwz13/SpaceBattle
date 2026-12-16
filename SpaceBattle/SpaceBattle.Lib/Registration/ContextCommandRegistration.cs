namespace SpaceBattle.Lib;

/// <summary>Builds a registration command. Execute it in the scope that owns the command key.</summary>
public static class ContextCommandRegistration
{
    public static ICommand ForPair<TTarget, TSource>(string dependencyKey, string targetRole, string sourceRole,
        Func<TTarget, TSource, ICommand> create, string repeatedRoleError = "Two different roles are required.") =>
        new TwoRoleCommandRegistration<TTarget, TSource>(dependencyKey, targetRole, sourceRole, create, repeatedRoleError);
}
