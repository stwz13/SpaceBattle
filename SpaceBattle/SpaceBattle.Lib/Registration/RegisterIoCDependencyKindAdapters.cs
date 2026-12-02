namespace SpaceBattle.Lib;

internal sealed class RegisterIoCDependencyKindAdapters(Type view,
    IReadOnlyDictionary<string, RegisterIoCDependencyGameRuleAdapter> adapters) : ICommand
{
    internal const string InstallForGame = "Adapters.ByKind.InstallForGame";

    internal static void InstallInGame()
    {
        var binding = TransactionScopeBindings.Inherited().FirstOrDefault(scope => scope.ContainsKey(InstallForGame));
        if (binding is not null)
            ((Action)binding[InstallForGame]([]))();
    }

    public void Execute()
    {
        var key = GeneratedNames.AdapterDependency(view);
        var fallback = TransactionScopeBindings.Inherited().FirstOrDefault(scope => scope.ContainsKey(key))?[key];
        IoCRegistrar.Register(key, args =>
        {
            if (args is [IGameItem item] && BattleItemProperties.Read<string>(item, SerializationDependencies.KindProperty) is { } kind
                && adapters.TryGetValue(kind, out var adapter))
                return adapter.Create(args);
            return fallback is not null ? fallback(args)
                : throw new KeyNotFoundException($"No adapter matches '{view}' and the supplied item.");
        });
    }
}
