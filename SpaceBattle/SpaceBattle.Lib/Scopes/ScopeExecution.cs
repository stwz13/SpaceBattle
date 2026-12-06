using System.Diagnostics.CodeAnalysis;
using App;

namespace SpaceBattle.Lib;

public static class ScopeExecution
{
    public static T InScope<T>(IGameScope scope, Func<T> action)
    {
        using var entered = scope.Enter();
        return action();
    }

    public static bool TryResolve<T>(string key, [MaybeNullWhen(false)] out T dependency) where T : class
    {
        if (TransactionScopeBindings.Inherited().Any(scope => scope.ContainsKey(key)))
        {
            dependency = Ioc.Resolve<T>(key);
            return true;
        }

        dependency = null;
        return false;
    }
}
