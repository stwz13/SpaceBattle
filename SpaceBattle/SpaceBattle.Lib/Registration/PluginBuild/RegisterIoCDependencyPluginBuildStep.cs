using App;

namespace SpaceBattle.Lib;

/// <summary>Register in the parent scope before starting games. Within a phase, names sort ordinally.</summary>
public static class RegisterIoCDependencyPluginBuildStep
{
    private const string Before = "GamePlugins.Build.Before.";
    private const string After = "GamePlugins.Build.After.";

    public static void BeforeBindings(string name, Func<IGamePluginBuildStep> create) => Register(Before, name, create);
    public static void AfterBindings(string name, Func<IGamePluginBuildStep> create) => Register(After, name, create);

    private static void Register(string prefix, string name, Func<IGamePluginBuildStep> create)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(create);
        var key = prefix + name;
        if (TransactionScopeBindings.Inherited().Any(scope => scope.ContainsKey(key)))
            throw new InvalidOperationException($"Build step '{key}' already exists.");
        IoCRegistrar.Register(key, _ => create() ?? throw new InvalidOperationException($"Build step '{key}' is null."));
    }

    internal static IEnumerable<IGamePluginBuildStep> Compose(IEnumerable<IGamePluginBuildStep> standard)
    {
        var keys = TransactionScopeBindings.Inherited().SelectMany(scope => scope.Keys)
            .Where(key => key.StartsWith(Before, StringComparison.Ordinal) || key.StartsWith(After, StringComparison.Ordinal))
            .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        IEnumerable<IGamePluginBuildStep> Resolve(string prefix) => keys
            .Where(key => key.StartsWith(prefix, StringComparison.Ordinal))
            .Select(key => Ioc.Resolve<IGamePluginBuildStep>(key));
        return Resolve(Before).Concat(standard).Concat(Resolve(After));
    }
}
