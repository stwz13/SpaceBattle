using Configuration = SpaceBattle.Lib.GamePluginConfiguration;
using System.Text.Json;
using System.Text.Json.Nodes;
using App;

namespace SpaceBattle.Lib;

/// <summary>Publishes a complete set of game registrations at a command boundary.</summary>
internal sealed class GamePluginScope(GameScope game, IGamePluginConfigurationBuilder builder) : IGameScope
{
    public GamePluginScope(GameScope game) : this(game, new GamePluginConfigurationBuilder(game)) { }

    private Configuration _active = new(game ?? throw new ArgumentNullException(nameof(game)), [], null,
        new Dictionary<string, GamePluginSnapshotSection>(StringComparer.Ordinal), null, []);
    private Configuration? _pending;
    private readonly IGamePluginConfigurationBuilder _builder = builder ?? throw new ArgumentNullException(nameof(builder));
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
    public JsonNode? Versions() => _active.Packages.Length == 0 && _active.Plan?.AvailableActions is null && _pending == null
        ? null : ModuleSnapshotAdapter.Capture(_active.Packages, _pending?.Packages ?? []);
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

    public void ActivateMechanics() => _activation.Activate(_active.Lifecycles, _services);
    public Task SuspensionCleanup => _activation.SuspensionCleanup;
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
        var candidate = Build(packages, plan);
        if (pending)
            _pending = candidate;
        else
            Publish(candidate);
    }

    public void CompleteTick()
    {
        foreach (var key in _active.TickListeners)
        {
            try { _services.Resolve<ICommittedTickListener>(key).OnCommittedTick(); }
            catch (Exception error) { System.Diagnostics.Trace.TraceError("Tick listener {0} failed: {1}", key, error); }
        }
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
        foreach (var schema in _active.Packages.SelectMany(package => package.Profile.Sections))
        {
            if (state[schema.Name] is { } value) schema.Read(schema.Version, value);
            else if (schema.Required) throw new FormatException($"Missing section '{schema.Name}'.");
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

    private Configuration Build(GamePluginPackage[] packages, GameRulePlan? plan) =>
        _builder.Build(packages, plan, _services, _active.Packages, _rules, Participants);

    private void Publish(Configuration configuration)
    {
        _activation.Change(_active.Scope, configuration.Scope, configuration.Lifecycles, _services);
        // A game can execute multiple queued commands per quantum under the same Enter().
        configuration.Scope.SetCurrent();
        Volatile.Write(ref _active, configuration);
    }

    private sealed class Services : IGamePluginServices
    {
        public void ExecuteAction(Action execute)
        {
            if (ScopeExecution.TryResolve<Action<Action>>(TransactionScopeBindings.ExecuteAction, out var run))
                run(execute);
            else execute();
        }

        public ITransactionUndo? Undo => Ioc.Resolve<Func<ITransactionUndo?>>(TransactionScopeBindings.Undo)();
        public T Resolve<T>(string key, params object[] arguments) => Ioc.Resolve<T>(key, arguments);
    }
}
