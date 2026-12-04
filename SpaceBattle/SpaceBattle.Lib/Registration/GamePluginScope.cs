using App;

namespace SpaceBattle.Lib;

/// <summary>Publishes the prepared IoC registrations at a command boundary on the game's thread.</summary>
internal sealed class GamePluginScope(GameScope game) : IGameScope
{
    private GameScope _active = game ?? throw new ArgumentNullException(nameof(game));
    private GamePluginPackage[] _packages = [];

    public IDisposable Enter() => Volatile.Read(ref _active).Enter();

    public string[] PackageNames() => _packages.Select(package => package.Name).ToArray();

    public void Add(GamePluginPackage package) =>
        Install([.. _packages.Where(existing => existing.Name != package.Name), package]);

    public void Install(GamePluginPackage[] packages)
    {
        var scope = ScopeExecution.InScope(game, () => Ioc.Resolve<object>("IoC.Scope.Create"));
        var candidate = new GameScope(scope);
        using (candidate.Enter())
        {
            var commands = new Dictionary<string, Func<IGamePluginServices, object[], ICommand>>(StringComparer.Ordinal);
            var factories = new Dictionary<string, Func<IGamePluginServices, object>>(StringComparer.Ordinal);
            IReadOnlyList<string>? phases = null;
            foreach (var package in packages)
            {
                foreach (var (key, factory) in package.Commands) commands[key] = factory;
                foreach (var (key, factory) in package.Services) factories[key] = factory;
                phases = package.TickPhases ?? phases;
            }

            var services = new Services();
            foreach (var (key, factory) in commands)
                IoCRegistrar.Register(key, args => factory(services, args));
            foreach (var (key, factory) in factories)
                IoCRegistrar.Register(key, _ => factory(services));
            if (phases is not null)
            {
                var registered = TransactionScopeBindings.Inherited().SelectMany(bindings => bindings.Keys).ToHashSet(StringComparer.Ordinal);
                var missing = phases.Where(phase => !registered.Contains(phase)).Distinct(StringComparer.Ordinal).ToArray();
                if (missing.Length != 0)
                    throw new InvalidOperationException($"Unknown tick phases: {string.Join(", ", missing)}.");
                var order = phases.ToArray();
                IoCRegistrar.Register(RegisterIoCDependencyGamePlugins.TickPhases, _ => order.ToArray());
            }
        }

        // A game can execute multiple queued commands per quantum under the same Enter().
        Ioc.Resolve<App.ICommand>("IoC.Scope.Current.Set", scope).Execute();
        Volatile.Write(ref _active, candidate);
        _packages = packages;
    }

    private sealed class Services : IGamePluginServices
    {
        public T Resolve<T>(string key, params object[] arguments) => Ioc.Resolve<T>(key, arguments);
    }
}
