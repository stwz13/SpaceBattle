namespace SpaceBattle.Lib;

public sealed class GameRuleAdapterModule : IServerExtension
{
    private readonly IReadOnlyDictionary<Type, RegisterIoCDependencyGameRuleAdapter> _registrations;
    private readonly IReadOnlyDictionary<Type, Dictionary<string, RegisterIoCDependencyGameRuleAdapter>> _byKind;

    public GameRuleAdapterModule(IEnumerable<RegisterIoCDependencyGameRuleAdapter> registrations)
    {
        ArgumentNullException.ThrowIfNull(registrations);
        var registered = registrations.ToArray();
        _registrations = registered.Where(registration => registration.Kind is null).ToDictionary(registration => registration.View);
        _byKind = registered.Where(registration => registration.Kind is not null).GroupBy(registration => registration.View)
            .ToDictionary(group => group.Key, group => group.ToDictionary(adapter => adapter.Kind!, StringComparer.Ordinal));
    }

    public void Configure(ServerExtensionRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.AfterCommands(_ =>
        {
            var bindings = TransactionScopeBindings.Inherited().SelectMany(scope => scope.Keys).ToHashSet(StringComparer.Ordinal);
            if (_registrations.Keys.FirstOrDefault(view => bindings.Contains(GeneratedNames.AdapterDependency(view))) is { } existing)
                throw new InvalidOperationException($"An adapter for '{existing}' is already registered.");
            foreach (var adapter in _registrations.Values) adapter.Execute();
            if (_byKind.Count != 0)
                IoCRegistrar.Register(RegisterIoCDependencyKindAdapters.InstallForGame, _ => (Action)(() =>
                {
                    foreach (var (view, adapters) in _byKind)
                        new RegisterIoCDependencyKindAdapters(view, adapters).Execute();
                }));
        });
    }
}
