using System.Text.Json.Nodes;
using System.Text.Json;

namespace SpaceBattle.Lib;

/// <summary>A package whose declarations have been prepared without entering a game scope.</summary>
public sealed class GamePluginPackage
{
    private GamePluginPackage(string name, Registration registration)
    {
        Name = name;
        Commands = new Dictionary<string, Func<IGamePluginServices, object[], ICommand>>(registration.Commands, StringComparer.Ordinal);
        GeneratedBindings = registration.GeneratedBindings;
        Services = new Dictionary<string, ServiceFactory>(registration.Services, StringComparer.Ordinal);
        SnapshotSections = new Dictionary<string, GamePluginSnapshotSection>(registration.SnapshotSections, StringComparer.Ordinal);
        PhaseCommands = registration.PhaseCommands.ToArray();
        Lifecycles = registration.Lifecycles.ToArray();
        TickPhases = registration.TickPhases;
        WaitForTick = registration.WaitForTick;
        ItemKinds = Array.AsReadOnly(registration.ItemKinds.Values.ToArray());
        Rules = Array.AsReadOnly(registration.Rules.Values.ToArray());
        Actions = Array.AsReadOnly(registration.Actions.Values.ToArray());
        RequiresGameStart = registration.RequiresGameStart;
    }

    public string Name { get; }
    public bool RequiresGameStart { get; }
    internal IReadOnlyDictionary<string, Func<IGamePluginServices, object[], ICommand>> Commands { get; }
    internal IReadOnlyList<GeneratedStrategy> GeneratedBindings { get; }
    internal IReadOnlyDictionary<string, ServiceFactory> Services { get; }
    internal IReadOnlyDictionary<string, GamePluginSnapshotSection> SnapshotSections { get; }
    internal IReadOnlyList<(string Phase, string Command)> PhaseCommands { get; }
    internal IReadOnlyList<Func<IGamePluginServices, IGameMechanicLifecycle>> Lifecycles { get; }
    public IReadOnlyList<GamePluginItemKind> ItemKinds { get; }
    public IReadOnlyList<GamePluginRule> Rules { get; }
    public IReadOnlyList<GamePluginAction> Actions { get; }
    internal IReadOnlyList<string>? TickPhases { get; }
    internal bool WaitForTick { get; }

    internal sealed record ServiceFactory(bool Shared, Func<IGamePluginServices, object> Create);

    public static GamePluginPackage Prepare(string name, IEnumerable<IGamePlugin> plugins, JsonElement settings = default) =>
        Prepare(name, plugins, settings, new RoslynSourceCompiler());

    public static GamePluginPackage Prepare(string name, IEnumerable<IGamePlugin> plugins, JsonElement settings,
        ISourceCompiler compiler)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(plugins);
        ArgumentNullException.ThrowIfNull(compiler);
        var registration = new Registration(settings);
        foreach (var plugin in plugins) plugin.Configure(registration);
        registration.PrepareGeneratedCommands(compiler);
        if (registration.Commands.Count == 0 && registration.Services.Count == 0
            && registration.SnapshotSections.Count == 0 && registration.Lifecycles.Count == 0
            && registration.TickPhases is null
            && registration.ItemKinds.Count == 0 && registration.Rules.Count == 0 && registration.Actions.Count == 0)
            throw new InvalidOperationException($"Game plugin '{name}' declares no changes.");
        return new GamePluginPackage(name, registration);
    }

    private sealed class Registration(JsonElement settings) : IGamePluginRegistration
    {
        private readonly Dictionary<string, (Type Type, Dependency[] Dependencies)> _generatedCommands = new(StringComparer.Ordinal);

        public IReadOnlyList<GeneratedStrategy> GeneratedBindings { get; private set; } = [];
        public JsonElement ServerSettings { get; } = settings.ValueKind == JsonValueKind.Undefined ? default : settings.Clone();
        public Dictionary<string, Func<IGamePluginServices, object[], ICommand>> Commands { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, ServiceFactory> Services { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, GamePluginSnapshotSection> SnapshotSections { get; } = new(StringComparer.Ordinal);
        public List<(string Phase, string Command)> PhaseCommands { get; } = [];
        public List<Func<IGamePluginServices, IGameMechanicLifecycle>> Lifecycles { get; } = [];
        public IReadOnlyList<string>? TickPhases { get; private set; }
        public bool WaitForTick { get; private set; }
        public Dictionary<string, GamePluginItemKind> ItemKinds { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, GamePluginRule> Rules { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, GamePluginAction> Actions { get; } = new(StringComparer.Ordinal);
        public bool RequiresGameStart { get; private set; }

        public void RegisterCommand(string key, Func<IGamePluginServices, object[], ICommand> create)
        {
            ArgumentNullException.ThrowIfNull(create);
            CheckCommandKey(key);
            Commands.Add(key, create);
        }

        public void RegisterGeneratedCommand<TCommand>(string key, params Dependency[] dependencies) where TCommand : ICommand
        {
            ArgumentNullException.ThrowIfNull(dependencies);
            CheckCommandKey(key);
            _generatedCommands.Add(key, (typeof(TCommand), dependencies.ToArray()));
        }

        public void PrepareGeneratedCommands(ISourceCompiler compiler)
        {
            if (_generatedCommands.Count == 0) return;

            var finder = new CommandFinder();
            var requests = _generatedCommands.Values.Select(request => request.Type).ToHashSet();
            var commands = requests.Select(type => type.Assembly).Distinct().SelectMany(finder.Find)
                .Where(command => requests.Contains(command.Command)).ToArray();
            if (requests.Except(commands.Select(command => command.Command)).FirstOrDefault() is { } invalid)
                throw new ArgumentException($"'{invalid}' must be a public command with a single adaptable interface parameter.");

            var preparation = new GeneratedStrategyPreparation(
                new AdapterSourceBuilder(), new StrategySourceBuilder(), compiler, App.Ioc.Resolve<object>);
            var bindings = preparation.Prepare(commands.Select(command => command.Interface), commands,
                _generatedCommands.Values.SelectMany(request => request.Dependencies));
            var factories = bindings.Where(binding => requests.Contains(binding.Type)).ToDictionary(binding => binding.Type);
            GeneratedBindings = bindings.Where(binding => !requests.Contains(binding.Type)).ToArray();
            foreach (var (key, request) in _generatedCommands)
            {
                var create = factories[request.Type].Create;
                Commands.Add(key, (_, args) => (ICommand)create(args));
            }
        }

        private void CheckCommandKey(string key)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            if (!GamePluginCommandKeys.Allows(key))
                throw new ArgumentException($"'{key}' is not an extensible game command key.", nameof(key));
            if (Commands.ContainsKey(key) || _generatedCommands.ContainsKey(key))
                throw new InvalidOperationException($"The plugin registers command '{key}' more than once.");
        }

        public void RegisterService<T>(GamePluginService<T> service, Func<IGamePluginServices, T> create) where T : class
        {
            ArgumentNullException.ThrowIfNull(service);
            ArgumentNullException.ThrowIfNull(create);
            if (!Services.TryAdd(service.Key, new ServiceFactory(service.Shared, services => create(services)
                ?? throw new InvalidOperationException($"The plugin returned no service for '{service.Key}'."))))
                throw new InvalidOperationException($"The plugin registers service '{service.Key}' more than once.");
        }

        public void RegisterSnapshotSection(string name, Func<IGamePluginServices, JsonNode?> save,
            Action<IGamePluginServices, JsonNode> restore)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(name);
            ArgumentNullException.ThrowIfNull(save);
            ArgumentNullException.ThrowIfNull(restore);
            if (!SnapshotSections.TryAdd(name, new GamePluginSnapshotSection(save, restore)))
                throw new InvalidOperationException($"The plugin registers snapshot section '{name}' more than once.");
        }

        public void ActivateAfterTick() => WaitForTick = true;

        public void RegisterPhaseCommand(string phase, string key, Func<IGamePluginServices, object[], ICommand> create)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(phase);
            RegisterCommand(key, create);
            PhaseCommands.Add((phase, key));
        }

        public void RegisterLifecycle(Func<IGamePluginServices, IGameMechanicLifecycle> create)
        {
            ArgumentNullException.ThrowIfNull(create);
            Lifecycles.Add(services => create(services));
        }

        public void RegisterItemKind(GamePluginItemKind kind)
        {
            ArgumentNullException.ThrowIfNull(kind);
            Add(ItemKinds, kind.Name, kind);
        }

        public void RegisterRuleParameter(GamePluginRule rule)
        {
            ArgumentNullException.ThrowIfNull(rule);
            rule.Validate(rule.Defaults);
            Add(Rules, rule.Name, rule);
        }

        public void RegisterAction(GamePluginAction action)
        {
            ArgumentNullException.ThrowIfNull(action);
            if (action.DefaultSteps.Count == 0 || !action.DefaultSteps.All(action.AllowedSteps.Contains)
                || action.AllowedSteps.Any(string.IsNullOrWhiteSpace))
                throw new ArgumentException($"Action '{action.Name}' must declare valid allowed steps.", nameof(action));
            Add(Actions, action.Name, action);
        }

        private static void Add<T>(Dictionary<string, T> registrations, string name, T value)
        {
            if (!registrations.TryAdd(name, value))
                throw new InvalidOperationException($"The plugin declares '{name}' more than once.");
        }

        public void RequireGameStart() => RequiresGameStart = true;

        public void SetTickPhases(params string[] phases)
        {
            ArgumentNullException.ThrowIfNull(phases);
            if (TickPhases is not null)
                throw new InvalidOperationException("The plugin defines the tick phase order more than once.");
            if (phases.Any(phase => string.IsNullOrWhiteSpace(phase) || !GamePluginCommandKeys.Allows(phase)))
                throw new ArgumentException("Tick phases must use extensible game command keys.", nameof(phases));
            TickPhases = Array.AsReadOnly(phases.ToArray());
        }
    }
}
