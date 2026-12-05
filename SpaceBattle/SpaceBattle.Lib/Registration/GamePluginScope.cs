using System.Runtime.CompilerServices;
using System.Text.Json.Nodes;
using App;

namespace SpaceBattle.Lib;

/// <summary>Publishes the prepared IoC registrations at a command boundary on the game's thread.</summary>
internal sealed class GamePluginScope(GameScope game) : IGameScope
{
    private Configuration _active = new(game ?? throw new ArgumentNullException(nameof(game)), [],
        new Dictionary<string, GamePluginSnapshotSection>(StringComparer.Ordinal));
    private Configuration? _pending;
    private readonly ConditionalWeakTable<GamePluginPackage.ServiceFactory, Lazy<object>> _shared = new();
    private readonly Services _services = new();

    public IDisposable Enter() => Volatile.Read(ref _active).Scope.Enter();

    public string[] PackageNames() => _active.Packages.Select(package => package.Name).ToArray();
    public string[] PendingNames() => _pending?.Packages.Select(package => package.Name).ToArray() ?? [];

    public void Add(GamePluginPackage package)
    {
        var current = _pending ?? _active;
        var candidate = Build([.. current.Packages.Where(existing => existing.Name != package.Name), package]);
        if (package.WaitForTick || _pending is not null)
            _pending = candidate;
        else
            Publish(candidate);
    }

    public void Install(GamePluginPackage[] packages) => Publish(Build(packages));

    public void Stage(GamePluginPackage[] packages) => _pending = Build(packages);

    public void CompleteTick()
    {
        if (_pending is not { } candidate) return;
        Publish(candidate);
        _pending = null;
    }

    public JsonObject? CaptureState()
    {
        var state = new JsonObject();
        foreach (var (name, section) in _active.Sections)
        {
            if (section.Save(_services) is { } data)
                state.Add(name, data.DeepClone());
        }
        return state.Count > 0 ? state : null;
    }

    public void ScheduleRestore(JsonObject state, ICommandReceiver afterItems)
    {
        foreach (var (name, data) in state)
        {
            if (!_active.Sections.TryGetValue(name, out var section) || data is null)
                throw new FormatException($"No active plugin can restore snapshot section '{name}'.");
            afterItems.Receive(new CallbackCommand(() => section.Restore(_services, data)));
        }
    }

    private Configuration Build(GamePluginPackage[] packages)
    {
        var scope = ScopeExecution.InScope(game, () => Ioc.Resolve<object>("IoC.Scope.Create"));
        var candidate = new GameScope(scope);
        var sections = new Dictionary<string, GamePluginSnapshotSection>(StringComparer.Ordinal);
        using (candidate.Enter())
        {
            var commands = new Dictionary<string, Func<IGamePluginServices, object[], ICommand>>(StringComparer.Ordinal);
            var factories = new Dictionary<string, GamePluginPackage.ServiceFactory>(StringComparer.Ordinal);
            IReadOnlyList<string>? phases = null;
            foreach (var package in packages)
            {
                foreach (var (key, factory) in package.Commands) commands[key] = factory;
                foreach (var (key, factory) in package.Services) factories[key] = factory;
                foreach (var (name, section) in package.SnapshotSections)
                {
                    if (!sections.TryAdd(name, section))
                        throw new InvalidOperationException($"More than one plugin owns snapshot section '{name}'.");
                }
                phases = package.TickPhases ?? phases;
            }

            if (commands.Keys.Intersect(factories.Keys, StringComparer.Ordinal).FirstOrDefault() is { } conflict)
                throw new InvalidOperationException($"'{conflict}' is registered as both a command and a service.");
            foreach (var (key, factory) in commands)
                IoCRegistrar.Register(key, args => factory(_services, args));
            foreach (var (key, factory) in factories)
                IoCRegistrar.Register(key, _ => factory.Shared
                    ? _shared.GetValue(factory, entry => new Lazy<object>(() => entry.Create(_services))).Value
                    : factory.Create(_services));
            if (phases is not null)
            {
                var registered = TransactionScopeBindings.Inherited().SelectMany(bindings => bindings.Keys).ToHashSet(StringComparer.Ordinal);
                var missing = phases.Where(phase => !registered.Contains(phase) || factories.ContainsKey(phase))
                    .Distinct(StringComparer.Ordinal).ToArray();
                if (missing.Length != 0)
                    throw new InvalidOperationException($"Unknown tick phases: {string.Join(", ", missing)}.");
                var order = phases.ToArray();
                IoCRegistrar.Register(RegisterIoCDependencyGamePlugins.TickPhases, _ => order.ToArray());
            }
        }
        return new Configuration(candidate, packages, sections);
    }

    private void Publish(Configuration configuration)
    {
        // A game can execute multiple queued commands per quantum under the same Enter().
        configuration.Scope.SetCurrent();
        Volatile.Write(ref _active, configuration);
    }

    private sealed record Configuration(GameScope Scope, GamePluginPackage[] Packages,
        IReadOnlyDictionary<string, GamePluginSnapshotSection> Sections);

    private sealed class Services : IGamePluginServices
    {
        public ITransactionUndo? Undo => Ioc.Resolve<Func<ITransactionUndo?>>(TransactionScopeBindings.Undo)();
        public T Resolve<T>(string key, params object[] arguments) => Ioc.Resolve<T>(key, arguments);
    }
}
