using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using App;

namespace SpaceBattle.Lib;

/// <summary>Publishes a complete set of game registrations at a command boundary.</summary>
internal sealed class GamePluginScope(GameScope game) : IGameScope
{
    private Configuration _active = new(game ?? throw new ArgumentNullException(nameof(game)), [], null,
        new Dictionary<string, GamePluginSnapshotSection>(StringComparer.Ordinal), []);
    private readonly List<GamePluginPackage> _builtIns = [];
    private Configuration? _pending;
    private readonly ConditionalWeakTable<GamePluginPackage.ServiceFactory, Lazy<object>> _shared = new();
    private readonly Services _services = new();
    private readonly GameMechanicActivation _activation = new();
    private GameActionRules? _rules;
    public IReadOnlyList<string> Participants { get; private set; } = [];
    public GameRulePlan? ActivePlan => _active.Plan;
    public GameActionRules? Rules => _active.Plan?.Rules ?? _rules;

    public IDisposable Enter() => Volatile.Read(ref _active).Scope.Enter();

    public string[] PackageNames() => _active.Packages.Select(package => package.Name).ToArray();
    public JsonNode? Save() => _active.Packages.Length == 0 && _active.Plan?.AvailableActions is null
        ? null : JsonSerializer.SerializeToNode(PackageNames());

    public JsonNode? SavePending() => _pending is { } pending
        ? pending.Plan == _active.Plan
            ? JsonSerializer.SerializeToNode(pending.Packages.Select(package => package.Name))
            : JsonSerializer.SerializeToNode(new
            {
                packages = pending.Packages.Select(package => package.Name),
                plan = pending.Plan is { } plan ? new
                {
                    actions = plan.Rules.Actions,
                    parameters = plan.Rules.Parameters,
                    plugins = plan.Rules.Plugins,
                    availableActions = plan.Rules.AvailableActions,
                } : null
            })
        : null;

    public void AddBuiltIn(IGamePlugin mechanic) =>
        _builtIns.Add(GamePluginPackage.Prepare(mechanic.GetType().FullName!, [mechanic]));

    public void PrependBuiltIns(IEnumerable<IGamePlugin> mechanics) =>
        _builtIns.InsertRange(0, mechanics.Select(mechanic => GamePluginPackage.Prepare(mechanic.GetType().FullName!, [mechanic])));

    public void InstallBuiltIns()
    {
        if (_builtIns.Count > 0) Install([]);
    }

    public void ActivateMechanics() => _activation.Activate(_active.Lifecycles, _services);
    public void SuspendMechanics() => _activation.Suspend();

    public void Add(GamePluginPackage package)
    {
        var current = _pending ?? _active;
        EnsureCanAddDuringGame([package]);
        if (current.Packages.Any(existing => existing.Name == package.Name && !ReferenceEquals(existing, package)
            && (existing.ItemKinds.Count > 0 || existing.Rules.Count > 0)))
            throw new InvalidOperationException("An active content package cannot be replaced during a game.");
        var candidate = Build([.. current.Packages.Where(existing => existing.Name != package.Name), package], current.Plan);
        if (package.WaitForTick || _pending is not null)
            _pending = candidate;
        else
            Publish(candidate);
    }

    public void Install(GamePluginPackage[] packages, GameRulePlan? plan = null) => Publish(Build(packages, plan));

    public void Stage(GamePluginPackage[] packages, GameRulePlan? plan) => _pending = Build(packages, plan);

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

    public void SetConfiguration(GameActionRules rules, IReadOnlyList<string>? participants)
    {
        _rules = rules;
        Participants = participants ?? [];
    }

    public void Apply(GameRulePlan plan, bool running)
    {
        var currentPackages = (_pending ?? _active).Packages;
        if (running && currentPackages.Any(package => !plan.Packages.Contains(package)))
            throw new InvalidOperationException("An active plugin cannot be removed or replaced during a game.");
        if (running) EnsureCanAddDuringGame(plan.Packages);
        if (running && Rules is { } current && !SameParameters(current, plan.Rules))
            throw new InvalidOperationException("Game parameters can only be changed before the start.");
        var candidate = Build(plan.Packages, plan);
        if (running && (_pending is not null || plan.Packages.Any(package => package.WaitForTick && !_active.Packages.Contains(package))))
            _pending = candidate;
        else
            Publish(candidate);
    }

    private void EnsureCanAddDuringGame(IEnumerable<GamePluginPackage> packages)
    {
        if (packages.Any(package => package.RequiresGameStart && !(_pending ?? _active).Packages.Contains(package)))
            throw new InvalidOperationException("The selected plugin can only be installed before the game starts.");
    }

    private static bool SameParameters(GameActionRules current, GameActionRules proposed) =>
        current.Parameters.Count == proposed.Parameters.Count && current.Parameters.All(pair =>
            proposed.Parameters.TryGetValue(pair.Key, out var value) && JsonElement.DeepEquals(pair.Value, value));

    private Configuration Build(GamePluginPackage[] packages, GameRulePlan? plan)
    {
        var scope = ScopeExecution.InScope(game, () => Ioc.Resolve<object>("IoC.Scope.Create"));
        var candidate = new GameScope(scope);
        var sections = new Dictionary<string, GamePluginSnapshotSection>(StringComparer.Ordinal);
        using (candidate.Enter())
        {
            var commands = new Dictionary<string, Func<IGamePluginServices, object[], ICommand>>(StringComparer.Ordinal);
            var factories = new Dictionary<string, GamePluginPackage.ServiceFactory>(StringComparer.Ordinal);
            IReadOnlyList<string>? phases = null;
            var composition = _builtIns.Concat(packages).ToArray();
            foreach (var package in composition)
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
            RegisterGeneratedBindings(composition);
            RegisterContent(packages, plan, commands.Keys.ToHashSet(StringComparer.Ordinal));
            var groups = composition.SelectMany(package => package.PhaseCommands)
                .Distinct()
                .ToLookup(entry => entry.Phase, entry => entry.Command, StringComparer.Ordinal);
            IoCRegistrar.Register(RegisterIoCDependencyGamePlugins.PhaseCommands, _ => groups);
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
        return new Configuration(candidate, packages, plan, sections,
            _builtIns.Concat(packages).SelectMany(package => package.Lifecycles).ToArray());
    }

    private static void RegisterGeneratedBindings(GamePluginPackage[] packages)
    {
        var generated = packages.SelectMany(package => package.GeneratedBindings).ToArray();
        if (generated.Length == 0) return;

        var inherited = TransactionScopeBindings.Inherited().SelectMany(scope => scope.Keys).ToHashSet(StringComparer.Ordinal);
        if (!inherited.Contains(GeneratedNames.PropertyWriter))
            RegisterIoCDependencyCodeGeneration.RegisterPropertyWriter();

        var available = inherited.Concat(generated.Select(binding => binding.Key)).ToHashSet(StringComparer.Ordinal);
        foreach (var group in generated.GroupBy(binding => binding.Key, StringComparer.Ordinal))
        {
            var binding = group.First();
            if (group.Any(other => other.Type != binding.Type || other.Dependency != binding.Dependency))
                throw new InvalidOperationException($"Conflicting generated bindings for '{binding.Key}'.");
            if (inherited.Contains(binding.Key)) continue;

            if (binding.InheritedProperty is { } property && available.Contains(property))
                IoCRegistrar.Register(binding.Key, args => Ioc.Resolve<object>(property, args));
            else
                IoCRegistrar.Register(binding.Key, binding.Create);
        }
    }

    private void RegisterContent(GamePluginPackage[] packages, GameRulePlan? plan, IReadOnlySet<string> steps)
    {
        if (plan is not null)
        {
            RegisterIoCDependencyGameActionRules.RegisterActions(plan.Actions, steps);
            if (plan.AvailableActions is { } available)
            {
                IoCRegistrar.Register(RegisterIoCDependencyGamePlugins.ActionPolicy, _ => (Func<string, bool>)available.Contains);
                new RegisterIoCDependencyFleetAccess(Participants, available.ToArray()).Execute();
            }
        }

        var parameters = (plan?.Rules ?? _rules)?.Parameters;
        foreach (var rule in packages.SelectMany(package => package.Rules))
        {
            var value = parameters is not null && parameters.TryGetValue(rule.Name, out var configured)
                ? configured : rule.Defaults;
            rule.Validate(value);
            IoCRegistrar.Register(GamePluginRule.SettingsKey(rule.Name), _ => value);
        }

        var kinds = packages.SelectMany(package => package.ItemKinds).ToDictionary(kind => kind.Name, StringComparer.Ordinal);
        var inherited = TransactionScopeBindings.Inherited().SelectMany(bindings => bindings.Keys).ToHashSet(StringComparer.Ordinal);
        foreach (var kind in kinds.Values)
        {
            if (inherited.Contains(SerializationDependencies.Schema(kind.Name)))
                throw new InvalidOperationException($"The item kind '{kind.Name}' already exists.");
            if (!_active.Packages.Any(package => package.ItemKinds.Any(existing => existing.Name == kind.Name))
                && Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage).GetSnapshot()
                    .Any(item => BattleItemProperties.Read<string>(item, SerializationDependencies.KindProperty) == kind.Name))
                throw new InvalidOperationException($"A game object already uses kind '{kind.Name}'.");
            new RegisterIoCDependencyItemKind(kind.Name, kind.Properties).Execute();
        }
        if (kinds.Count > 0)
            IoCRegistrar.Register(RegisterIoCDependencyGamePlugins.CreateKindPolicy, _ =>
                (Func<string, bool>)(kind => !kinds.TryGetValue(kind, out var descriptor) || !descriptor.ServerManaged));
    }

    private void Publish(Configuration configuration)
    {
        _activation.Change(_active.Scope, configuration.Scope, configuration.Lifecycles, _services);
        // A game can execute multiple queued commands per quantum under the same Enter().
        configuration.Scope.SetCurrent();
        Volatile.Write(ref _active, configuration);
    }

    private sealed record Configuration(GameScope Scope, GamePluginPackage[] Packages, GameRulePlan? Plan,
        IReadOnlyDictionary<string, GamePluginSnapshotSection> Sections,
        IReadOnlyList<Func<IGamePluginServices, IGameMechanicLifecycle>> Lifecycles);

    private sealed class Services : IGamePluginServices
    {
        public ITransactionUndo? Undo => Ioc.Resolve<Func<ITransactionUndo?>>(TransactionScopeBindings.Undo)();
        public T Resolve<T>(string key, params object[] arguments) => Ioc.Resolve<T>(key, arguments);
    }
}
