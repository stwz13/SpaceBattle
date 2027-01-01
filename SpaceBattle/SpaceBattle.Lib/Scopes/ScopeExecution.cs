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

    public static bool TryResolve<T>(string key, [MaybeNullWhen(false)] out T dependency) where T : class =>
        TryResolve(key, out dependency, []);

    public static bool TryResolve<T>(string key, [MaybeNullWhen(false)] out T dependency, params object[] arguments) where T : class
    {
        if (TransactionScopeBindings.Inherited().Any(scope => scope.ContainsKey(key)))
        {
            dependency = Ioc.Resolve<T>(key, arguments);
            return true;
        }

        dependency = null;
        return false;
    }
}
