namespace SpaceBattle.Lib;

public sealed class GameRuleAdapterModule(IEnumerable<RegisterIoCDependencyGameRuleAdapter> registrations) : IServerExtension
{
    private readonly IReadOnlyDictionary<Type, RegisterIoCDependencyGameRuleAdapter> _registrations =
        registrations.ToDictionary(registration => registration.View);

    public void Configure(ServerExtensionRegistration registration)
    {
        ArgumentNullException.ThrowIfNull(registration);
        registration.AfterCommands(_ =>
        {
            var bindings = TransactionScopeBindings.Inherited().SelectMany(scope => scope.Keys).ToHashSet(StringComparer.Ordinal);
            if (_registrations.Keys.FirstOrDefault(view => bindings.Contains(GeneratedNames.AdapterDependency(view))) is { } existing)
                throw new InvalidOperationException($"An adapter for '{existing}' is already registered.");
            foreach (var adapter in _registrations.Values) adapter.Execute();
        });
    }
}
