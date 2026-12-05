using System.Runtime.CompilerServices;
using System.Text.Json;
using System.Text.Json.Nodes;
using App;

namespace SpaceBattle.Lib;

/// <summary>Publishes a complete set of game registrations at a command boundary.</summary>
internal sealed class GamePluginScope(GameScope game) : IGameScope
{
    private Configuration _active = new(game ?? throw new ArgumentNullException(nameof(game)), [], [], null,
        new Dictionary<string, GamePluginSnapshotSection>(StringComparer.Ordinal), null, []);
    private readonly List<GamePluginPackage> _builtIns = [];
    private Configuration? _pending;
    private readonly ConditionalWeakTable<GamePluginPackage.ServiceFactory, Lazy<object>> _shared = new();
    private readonly Services _services = new();
    private readonly GameMechanicActivation _activation = new();
    private GameActionRules? _rules;
    public IReadOnlyList<string> Participants { get; private set; } = [];
    public GameRulePlan? ActivePlan => _active.Plan;
    public bool RunsTick => _active.Tick is not null;
    public bool CanRunTick() => _active.Tick?.ShouldRun(_services) ?? false;
    public IManagedGameHost? Host { get; set; }
    public Action StopTick { get; set; } = () => { };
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
        if (_builtIns.Count > 0) Publish(Build([], null));
    }

    public void ActivateMechanics() => _activation.Activate(_active.Lifecycles, _services);
    public void SuspendMechanics() => _activation.Suspend();

    public void Initialize()
    {
        foreach (var initialize in _active.Packages.SelectMany(package => package.Initializers))
            initialize(_services);
    }

    public void Add(GamePluginPackage package)
    {
        var current = _pending ?? _active;
        EnsureCanAddDuringGame([package]);
        if (current.Packages.Contains(package)) return;
        if (current.Packages.Any(existing => existing.Name == package.Name))
            throw new InvalidOperationException($"An active plugin '{package.Name}' cannot be replaced during a game.");
        if (package.Actions.Count > 0)
            throw new InvalidOperationException($"Select the player actions of plugin '{package.Name}' through the game rules.");
        var candidate = Build([.. current.Packages, package], current.Plan);
        if (package.WaitForTick || _pending is not null)
            _pending = candidate;
        else
            Publish(candidate);
    }

    public void Restore(GamePluginPackage[] packages, GameRulePlan? plan, bool pending)
    {
        // Keep the registrations of old running games whose saved packages overlaid stock commands.
        var candidate = Build(packages, plan, plan?.ControlsTick == true ? [] : packages);
        if (pending)
            _pending = candidate;
        else
            Publish(candidate);
    }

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

    private Configuration Build(GamePluginPackage[] packages, GameRulePlan? plan, GamePluginPackage[]? restored = null)
    {
        packages = GamePluginCompatibility.Order(packages);
        var existing = (restored ?? (_pending ?? _active).RestoredPackages).Where(packages.Contains).ToArray();
        var composition = _builtIns.Concat(packages).ToArray();
        var macros = new GamePluginMacroComposition(composition);
        var tick = composition.Select(package => package.Tick).OfType<GamePluginPackage.GamePluginTick>().SingleOrDefault();
        var scope = ScopeExecution.InScope(game, () => Ioc.Resolve<object>("IoC.Scope.Create"));
        var candidate = new GameScope(scope);
        var sections = new Dictionary<string, GamePluginSnapshotSection>(StringComparer.Ordinal);
        using (candidate.Enter())
        {
            var commands = new Dictionary<string, Func<IGamePluginServices, object[], ICommand>>(StringComparer.Ordinal);
            var factories = new Dictionary<string, GamePluginPackage.ServiceFactory>(StringComparer.Ordinal);
            IReadOnlyList<string>? phases = null;
            var inherited = TransactionScopeBindings.Inherited().SelectMany(bindings => bindings.Keys);
            GamePluginCompatibility.ValidateKeys(packages.Except(existing), _builtIns.Concat(existing), inherited, []);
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
            var properties = composition.SelectMany(package => package.GeneratedProperties).ToArray();
            foreach (var package in composition)
                GeneratedStrategyRegistration.Execute(package.GeneratedViews, package.GeneratedCommands, properties);
            foreach (var (key, resolve) in composition.SelectMany(package => package.DependenciesByKey))
                IoCRegistrar.Register(key, args => resolve(_services, args));
            BindPropertyWriters(composition);
            macros.Register((key, args) => Ioc.Resolve<ICommand>(key, args));
            if (tick is not null)
            {
                if (phases is not null)
                    throw new InvalidOperationException("Only one package can define the tick.");
                RegisterIoCDependencyGameTicks.BindInputs(() => [tick.Macro.Key], () => tick.Arguments(_services));
            }
            var bindings = TransactionScopeBindings.Inherited().SelectMany(scope => scope.Keys).ToHashSet(StringComparer.Ordinal);
            foreach (var key in composition.SelectMany(package => package.RequiredKeys).Distinct(StringComparer.Ordinal))
                if (!bindings.Contains(key)) throw new InvalidOperationException($"No plugin provides required dependency '{key}'.");
            RegisterContent(packages, plan, composition.SelectMany(package => package.CommandKeys).ToHashSet(StringComparer.Ordinal));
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
        return new Configuration(candidate, packages, existing, plan, sections,
            tick,
            composition.SelectMany(package => package.Lifecycles).ToArray());
    }

    private void BindPropertyWriters(IEnumerable<GamePluginPackage> composition)
    {
        var writers = composition.SelectMany(package => package.PropertyWriters).ToDictionary();
        if (writers.Count == 0) return;
        var fallback = Ioc.Resolve<Func<System.Reflection.PropertyInfo, IGameItem, object, ICommand>>(GeneratedNames.PropertyWriter);
        IoCRegistrar.Register(GeneratedNames.PropertyWriter, _ =>
            (Func<System.Reflection.PropertyInfo, IGameItem, object, ICommand>)((property, item, value) =>
            {
                var original = fallback(property, item, value);
                return writers.TryGetValue((property.DeclaringType!, property.Name), out var write)
                    ? write(_services, item, value, original) : original;
            }));
    }

    private void RegisterContent(GamePluginPackage[] packages, GameRulePlan? plan, IReadOnlySet<string> steps)
    {
        if (plan is not null)
        {
            foreach (var command in steps)
                RegisterIoCDependencyRuleCommand.FromExisting(command).Execute();
            RegisterIoCDependencyGameActionRules.RegisterActions(plan.Actions, steps);
            if (plan.AvailableActions is { } available)
            {
                if (plan.UsePluginActions)
                    new RegisterIoCDependencyFleetOrders(packages.SelectMany(package => package.Actions)
                        .Select(action => action.ContextOrder).OfType<FleetContextOrder>()).BindInterpreter();
                IoCRegistrar.Register(RegisterIoCDependencyGamePlugins.ActionPolicy, _ => (Func<string, bool>)available.Contains);
                new RegisterIoCDependencyFleetAccess(Participants, available.ToArray()).Execute();
            }
        }

        var parameters = (plan?.Rules ?? _rules)?.Parameters;
        foreach (var rule in packages.SelectMany(package => package.Rules))
        {
            var value = parameters is not null && parameters.TryGetValue(rule.Name, out var configured)
                ? configured : rule.Defaults;
            if (value.ValueKind != JsonValueKind.Undefined) rule.Validate(value);
            IoCRegistrar.Register(GamePluginRule.SettingsKey(rule.Name), _ => value);
        }

        var kinds = packages.SelectMany(package => package.ItemKinds).ToDictionary(kind => kind.Name, StringComparer.Ordinal);
        var inherited = TransactionScopeBindings.Inherited().SelectMany(bindings => bindings.Keys).ToHashSet(StringComparer.Ordinal);
        var properties = packages.SelectMany(package => package.ItemProperties)
            .ToLookup(entry => entry.Kind, entry => entry.Property, StringComparer.Ordinal);
        foreach (var kind in kinds.Values)
        {
            if (inherited.Contains(SerializationDependencies.Schema(kind.Name)))
                throw new InvalidOperationException($"The item kind '{kind.Name}' already exists.");
            if (!_active.Packages.Any(package => package.ItemKinds.Any(existing => existing.Name == kind.Name))
                && Ioc.Resolve<IGameItemStorage>(GameItemStorageDependencies.Storage).GetSnapshot()
                    .Any(item => BattleItemProperties.Read<string>(item, SerializationDependencies.KindProperty) == kind.Name))
                throw new InvalidOperationException($"A game object already uses kind '{kind.Name}'.");
            var fields = kind.Properties.Concat(properties[kind.Name])
                .GroupBy(property => property.TrimEnd('?'), StringComparer.Ordinal)
                .Select(group => group.Contains(group.Key, StringComparer.Ordinal) ? group.Key : group.First());
            new RegisterIoCDependencyItemKind(kind.Name, fields.ToArray()).Execute();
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

    private sealed record Configuration(GameScope Scope, GamePluginPackage[] Packages, GamePluginPackage[] RestoredPackages, GameRulePlan? Plan,
        IReadOnlyDictionary<string, GamePluginSnapshotSection> Sections, GamePluginPackage.GamePluginTick? Tick,
        IReadOnlyList<Func<IGamePluginServices, IGameMechanicLifecycle>> Lifecycles);

    private sealed class Services : IGamePluginServices
    {
        public ITransactionUndo? Undo => Ioc.Resolve<Func<ITransactionUndo?>>(TransactionScopeBindings.Undo)();
        public T Resolve<T>(string key, params object[] arguments) => Ioc.Resolve<T>(key, arguments);
    }
}
