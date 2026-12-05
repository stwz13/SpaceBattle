using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.Json;

namespace SpaceBattle.Lib;

/// <summary>A package whose declarations have been prepared without entering a game scope.</summary>
public sealed class GamePluginPackage
{
    private GamePluginPackage(string name, Registration registration, string[] dependencies)
    {
        Name = name;
        Dependencies = Array.AsReadOnly(dependencies);
        Commands = new Dictionary<string, Func<IGamePluginServices, object[], ICommand>>(registration.Commands, StringComparer.Ordinal);
        Services = new Dictionary<string, ServiceFactory>(registration.Services, StringComparer.Ordinal);
        SnapshotSections = new Dictionary<string, GamePluginSnapshotSection>(registration.SnapshotSections, StringComparer.Ordinal);
        Macros = new Dictionary<string, GamePluginMacro>(registration.Macros, StringComparer.Ordinal);
        MacroSteps = registration.MacroSteps.ToArray();
        Lifecycles = registration.Lifecycles.ToArray();
        TickPhases = registration.TickPhases;
        WaitForTick = registration.WaitForTick;
        ItemKinds = Array.AsReadOnly(registration.ItemKinds.Values.ToArray());
        Rules = Array.AsReadOnly(registration.Rules.Values.ToArray());
        Actions = Array.AsReadOnly(registration.Actions.Values.ToArray());
        RequiresGameStart = registration.RequiresGameStart || registration.TickPhases is not null;
    }

    public string Name { get; }
    public bool RequiresGameStart { get; }
    public IReadOnlyList<string> Dependencies { get; }
    internal IReadOnlyDictionary<string, Func<IGamePluginServices, object[], ICommand>> Commands { get; }
    internal IReadOnlyDictionary<string, ServiceFactory> Services { get; }
    internal IReadOnlyDictionary<string, GamePluginSnapshotSection> SnapshotSections { get; }
    internal IReadOnlyDictionary<string, GamePluginMacro> Macros { get; }
    internal IReadOnlyList<MacroStep> MacroSteps { get; }
    internal IEnumerable<string> CommandKeys => Commands.Keys.Concat(Macros.Keys);
    internal sealed record MacroStep(GamePluginMacro Macro, string Command);
    internal IReadOnlyList<Func<IGamePluginServices, IGameMechanicLifecycle>> Lifecycles { get; }
    public IReadOnlyList<GamePluginItemKind> ItemKinds { get; }
    public IReadOnlyList<GamePluginRule> Rules { get; }
    public IReadOnlyList<GamePluginAction> Actions { get; }
    internal IReadOnlyList<string>? TickPhases { get; }
    internal bool WaitForTick { get; }

    internal sealed record ServiceFactory(bool Shared, Func<IGamePluginServices, object> Create);

    public static GamePluginPackage Prepare(string name, IEnumerable<IGamePlugin> plugins, JsonElement settings = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(plugins);
        var registration = new Registration(settings);
        var modules = plugins.ToArray();
        var dependencies = modules.SelectMany(plugin => plugin.GetType().GetCustomAttributes<DependsOnAttribute>())
            .SelectMany(attribute => attribute.Packages).Distinct(StringComparer.Ordinal).ToArray();
        foreach (var plugin in modules) plugin.Configure(registration);
        if (registration.Commands.Count == 0 && registration.Services.Count == 0
            && registration.SnapshotSections.Count == 0 && registration.Lifecycles.Count == 0
            && registration.TickPhases is null && registration.Macros.Count == 0
            && registration.ItemKinds.Count == 0 && registration.Rules.Count == 0 && registration.Actions.Count == 0)
            throw new InvalidOperationException($"Game plugin '{name}' declares no changes.");
        return new GamePluginPackage(name, registration, dependencies);
    }

    private sealed class Registration(JsonElement settings) : IGamePluginRegistration
    {
        public JsonElement ServerSettings { get; } = settings.ValueKind == JsonValueKind.Undefined ? default : settings.Clone();
        public Dictionary<string, Func<IGamePluginServices, object[], ICommand>> Commands { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, ServiceFactory> Services { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, GamePluginSnapshotSection> SnapshotSections { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, GamePluginMacro> Macros { get; } = new(StringComparer.Ordinal);
        public List<MacroStep> MacroSteps { get; } = [];
        public List<Func<IGamePluginServices, IGameMechanicLifecycle>> Lifecycles { get; } = [];
        public IReadOnlyList<string>? TickPhases { get; private set; }
        public bool WaitForTick { get; private set; }
        public Dictionary<string, GamePluginItemKind> ItemKinds { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, GamePluginRule> Rules { get; } = new(StringComparer.Ordinal);
        public Dictionary<string, GamePluginAction> Actions { get; } = new(StringComparer.Ordinal);
        public bool RequiresGameStart { get; private set; }

        public void RegisterCommand(string key, Func<IGamePluginServices, object[], ICommand> create)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentNullException.ThrowIfNull(create);
            if (!GamePluginCommandKeys.Allows(key))
                throw new ArgumentException($"'{key}' is not an extensible game command key.", nameof(key));
            if (Macros.ContainsKey(key) || !Commands.TryAdd(key, create))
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

        public void RegisterMacro(GamePluginMacro macro)
        {
            ArgumentNullException.ThrowIfNull(macro);
            if (!GamePluginCommandKeys.AllowsMacro(macro.Key))
                throw new ArgumentException($"'{macro.Key}' is not an extensible game command key.", nameof(macro));
            if (Commands.ContainsKey(macro.Key))
                throw new InvalidOperationException($"The plugin registers command '{macro.Key}' more than once.");
            Add(Macros, macro.Key, macro);
        }

        public void RegisterMacroStep(GamePluginMacro macro, string key, Func<IGamePluginServices, object[], ICommand> create)
        {
            ArgumentNullException.ThrowIfNull(macro);
            RegisterCommand(key, create);
            MacroSteps.Add(new MacroStep(macro, key));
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
