using System.Reflection;
using System.Text.Json.Nodes;
using System.Text.Json;

namespace SpaceBattle.Lib;

/// <summary>A package whose declarations have been prepared without entering a game scope.</summary>
public sealed class GamePluginPackage
{
    private GamePluginPackage(string name, Registration registration, string[] dependencies, PluginProfile profile)
    {
        Name = name;
        Profile = profile.Freeze(name, registration.SnapshotSections.Keys);
        Dependencies = Array.AsReadOnly(dependencies);
        Commands = new Dictionary<string, Func<IGamePluginServices, object[], ICommand>>(registration.Commands, StringComparer.Ordinal);
        Services = new Dictionary<string, ServiceFactory>(registration.Services, StringComparer.Ordinal);
        SnapshotSections = new Dictionary<string, GamePluginSnapshotSection>(registration.SnapshotSections, StringComparer.Ordinal);
        Macros = new Dictionary<string, GamePluginMacro>(registration.Macros, StringComparer.Ordinal);
        MacroSteps = registration.MacroSteps.ToArray();
        Lifecycles = registration.Lifecycles.ToArray();
        Tick = registration.Tick;
        RequiredCommands = registration.RequiredCommands.ToArray();
        RequiredKeys = registration.RequiredKeys.ToArray();
        Requirements = registration.Requirements.ToArray();
        DependencyTypes = new Dictionary<string, Type>(registration.DependencyTypes);
        GeneratedCommands = registration.GeneratedCommands.ToArray();
        GeneratedViews = registration.GeneratedViews.ToArray();
        GeneratedProperties = registration.GeneratedProperties.ToArray();
        DependenciesByKey = new Dictionary<string, Func<IGamePluginServices, object[], object>>(registration.DependenciesByKey);
        PropertyWriters = new Dictionary<(Type, string), PropertyWriter>(registration.PropertyWriters);
        WaitForTick = registration.WaitForTick;
        ItemKinds = Array.AsReadOnly(registration.ItemKinds.Values.ToArray());
        ItemProperties = registration.ItemProperties.ToArray();
        Initializers = registration.Initializers.ToArray();
        Rules = Array.AsReadOnly(registration.Rules.Values.ToArray());
        Actions = Array.AsReadOnly(registration.Actions.Values.ToArray());
        RequiresGameStart = registration.RequiresGameStart || registration.Tick is not null;
    }

    public IEnumerable<IGameContextOrder> OrderSchemas => Actions.Select(action => action.ContextOrder).OfType<IGameContextOrder>();
    internal PluginProfile Profile { get; }
    public IReadOnlyList<IGameRuleComponent> RuleComponents { get; private init; } = [];
    public string Name { get; }
    public bool RequiresGameStart { get; }
    public IReadOnlyList<string> Dependencies { get; }
    internal IReadOnlyDictionary<string, Func<IGamePluginServices, object[], ICommand>> Commands { get; }
    internal IReadOnlyDictionary<string, ServiceFactory> Services { get; }
    internal IReadOnlyDictionary<string, GamePluginSnapshotSection> SnapshotSections { get; }
    internal IReadOnlyDictionary<string, GamePluginMacro> Macros { get; }
    internal IReadOnlyList<MacroStep> MacroSteps { get; }
    internal IEnumerable<string> CommandKeys => Commands.Keys.Concat(Macros.Keys)
        .Concat(GeneratedCommands.Select(entry => GeneratedNames.CommandDependency(entry.Command)));
    internal sealed record MacroStep(GamePluginMacro Macro, string Command, string? After = null, string? Before = null);
    internal IReadOnlyList<Func<IGamePluginServices, IGameMechanicLifecycle>> Lifecycles { get; }
    public IReadOnlyList<GamePluginItemKind> ItemKinds { get; }
    internal IReadOnlyList<(string Kind, string Property)> ItemProperties { get; }
    internal IReadOnlyList<Action<IGamePluginServices>> Initializers { get; }
    public IReadOnlyList<GamePluginRule> Rules { get; }
    public IReadOnlyList<GamePluginAction> Actions { get; }
    internal IReadOnlyDictionary<string, Func<IGamePluginServices, object[], object>> DependenciesByKey { get; }
    internal delegate ICommand PropertyWriter(IGamePluginServices services, IGameItem item, object value, ICommand write);
    internal IReadOnlyDictionary<(Type View, string Property), PropertyWriter> PropertyWriters { get; }
    internal bool WaitForTick { get; }
    internal GamePluginTick? Tick { get; }
    internal IReadOnlyList<GamePluginMacro> RequiredCommands { get; }
    internal IReadOnlyList<(string Key, Type Type)> Requirements { get; }
    internal IReadOnlyDictionary<string, Type> DependencyTypes { get; }
    internal IReadOnlyList<string> RequiredKeys { get; }
    internal IReadOnlyList<(Type Command, Type Interface)> GeneratedCommands { get; }
    internal IReadOnlyList<Type> GeneratedViews { get; }
    internal IReadOnlyList<Dependency> GeneratedProperties { get; }

    internal sealed record GamePluginTick(GamePluginMacro Macro, Func<IGamePluginServices, object[]> Arguments,
        Func<IGamePluginServices, bool> ShouldRun);

    internal sealed record ServiceFactory(Type ProvidedType, bool Shared,
        IReadOnlyList<(string Key, Type Type)> Inputs, Func<IGamePluginServices, object> Create);

    public static GamePluginPackage Prepare(string name, IEnumerable<IGamePlugin> plugins,
        JsonElement settings = default, IEnumerable<Type>? exportedTypes = null)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(plugins);
        var registration = new Registration(settings);
        var modules = plugins.ToArray();
        var dependencies = modules.SelectMany(plugin => plugin.GetType().GetCustomAttributes<DependsOnAttribute>())
            .SelectMany(attribute => attribute.Packages).Distinct(StringComparer.Ordinal).ToArray();
        foreach (var plugin in modules) plugin.Configure(registration);
        var exports = exportedTypes ?? modules.Select(plugin => plugin.GetType().Assembly).Distinct()
            .SelectMany(assembly => assembly.GetExportedTypes());
        var components = exports.Where(type => typeof(IGameRuleComponent).IsAssignableFrom(type))
            .Where(type => !type.IsAbstract)
            .Where(type => !type.ContainsGenericParameters)
            .Select(type => (IGameRuleComponent)Activator.CreateInstance(type)!)
            .ToArray();
        if (registration.Commands.Count == 0 && registration.Services.Count == 0
            && registration.SnapshotSections.Count == 0 && registration.Lifecycles.Count == 0
            && registration.Macros.Count == 0
            && registration.ItemKinds.Count == 0 && registration.Rules.Count == 0 && registration.Actions.Count == 0
            && registration.Tick is null && registration.GeneratedViews.Count == 0
            && registration.DependenciesByKey.Count == 0 && registration.PropertyWriters.Count == 0
            && components.Length == 0
            && registration.ItemProperties.Count == 0 && registration.Initializers.Count == 0)
            throw new InvalidOperationException($"Game plugin '{name}' declares no changes.");
        var profile = modules.OfType<IVersionedGamePlugin>().SingleOrDefault()?.Profile ?? new PluginProfile();
        return new GamePluginPackage(name, registration, dependencies, profile)
        {
            RuleComponents = Array.AsReadOnly(components)
        };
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
        public bool WaitForTick { get; private set; }
        public GamePluginTick? Tick { get; private set; }
        public List<GamePluginMacro> RequiredCommands { get; } = [];
        public List<string> RequiredKeys { get; } = [];

        public List<(string Key, Type Type)> Requirements { get; } = [];
        public Dictionary<string, Type> DependencyTypes { get; } = new(StringComparer.Ordinal);

        public void RequireDependency<T>(string key) where T : notnull
        {
            RequireDependency(key);
            Requirements.Add((key, typeof(T)));
        }

        public void RequireDependency(string key)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            RequiredKeys.Add(key);
        }
        public List<(Type Command, Type Interface)> GeneratedCommands { get; } = [];
        public List<Type> GeneratedViews { get; } = [];
        public List<Dependency> GeneratedProperties { get; } = [];
        public Dictionary<string, Func<IGamePluginServices, object[], object>> DependenciesByKey { get; } = new(StringComparer.Ordinal);
        public Dictionary<(Type, string), PropertyWriter> PropertyWriters { get; } = [];

        public void RegisterDependency<T>(string key, Func<IGamePluginServices, object[], T> resolve) where T : notnull
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            ArgumentNullException.ThrowIfNull(resolve);
            if (!key.StartsWith("Plugins.", StringComparison.Ordinal) || key.Length == "Plugins.".Length || key != key.Trim())
                throw new ArgumentException("Expected a dependency in the Plugins namespace.", nameof(key));
            Add(DependenciesByKey, key, (services, args) => resolve(services, args));
            DependencyTypes.Add(key, typeof(T));
        }

        public void RegisterPropertyWriter<TView>(string property,
            Func<IGamePluginServices, IGameItem, object, ICommand, ICommand> write)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(property);
            ArgumentNullException.ThrowIfNull(write);
            var view = typeof(TView);
            var member = InterfaceInspector.Properties(view).SingleOrDefault(info => info.Name == property);
            if (member?.CanWrite != true)
                throw new ArgumentException($"'{property}' is not writable on '{view}'.", nameof(property));
            PropertyWriters.Add((member.DeclaringType!, property), (services, item, value, original) =>
                write(services, item, value, original));
            RequireGameStart();
        }

        public void RunTick(GamePluginMacro tick, Func<IGamePluginServices, object[]> arguments,
            Func<IGamePluginServices, bool>? shouldRun)
        {
            ArgumentNullException.ThrowIfNull(tick);
            ArgumentNullException.ThrowIfNull(arguments);
            if (Tick is not null)
                throw new InvalidOperationException("The plugin already defines the repeated tick.");
            RequireCommand(tick);
            Tick = new GamePluginTick(tick, arguments, shouldRun ?? (_ => true));
        }

        public void RequireCommand(GamePluginMacro command)
        {
            ArgumentNullException.ThrowIfNull(command);
            RequiredCommands.Add(command);
        }

        public void RegisterGeneratedCommands(params Type[] commands)
        {
            ArgumentNullException.ThrowIfNull(commands);
            var found = commands.Select(command => command.Assembly).Distinct()
                .SelectMany(new CommandFinder().Find).ToDictionary(entry => entry.Command);
            foreach (var command in commands)
            {
                if (!found.TryGetValue(command, out var entry))
                    throw new ArgumentException($"Cannot generate a factory for '{command}'.", nameof(commands));

                GeneratedCommands.Add(entry);
                GeneratedViews.Add(entry.Interface);
            }
            if (commands.Length > 0) RequireGameStart();
        }

        public void RegisterGeneratedAdapters(IEnumerable<Type> views, IEnumerable<Dependency> properties)
        {
            ArgumentNullException.ThrowIfNull(views);
            ArgumentNullException.ThrowIfNull(properties);
            GeneratedViews.AddRange(views);
            GeneratedProperties.AddRange(properties);
            RequireGameStart();
        }
        public Dictionary<string, GamePluginItemKind> ItemKinds { get; } = new(StringComparer.Ordinal);
        public List<(string Kind, string Property)> ItemProperties { get; } = [];
        public List<Action<IGamePluginServices>> Initializers { get; } = [];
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
            var factory = new ServiceFactory(typeof(T), service.Shared, service.Inputs, services => create(services)
                ?? throw new InvalidOperationException($"The plugin returned no service for '{service.Key}'."));
            Add(Services, service.Key, factory);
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
            if (!GamePluginCommandKeys.Allows(macro.Key))
                throw new ArgumentException($"'{macro.Key}' is not an extensible game command key.", nameof(macro));
            if (Commands.ContainsKey(macro.Key))
                throw new InvalidOperationException($"The plugin registers command '{macro.Key}' more than once.");
            Add(Macros, macro.Key, macro);
        }

        public void RegisterMacroStep(GamePluginMacro macro, string key, Func<IGamePluginServices, object[], ICommand> create) =>
            RegisterMacroStep(macro, key, create, null, null);

        public void RegisterMacroStep(GamePluginMacro macro, string key, Func<IGamePluginServices, object[], ICommand> create,
            string? after, string? before)
        {
            ArgumentNullException.ThrowIfNull(macro);
            RegisterCommand(key, create);
            MacroSteps.Add(new MacroStep(macro, key, after, before));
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

        public void RegisterItemProperties(string kind, params string[] properties)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(kind);
            ArgumentNullException.ThrowIfNull(properties);
            foreach (var property in properties) ArgumentException.ThrowIfNullOrWhiteSpace(property);
            ItemProperties.AddRange(properties.Select(property => (kind, property)));
            RequireGameStart();
        }

        public void RegisterInitialization(Action<IGamePluginServices> initialize)
        {
            ArgumentNullException.ThrowIfNull(initialize);
            Initializers.Add(initialize);
            RequireGameStart();
        }

        public void RegisterRuleParameter(GamePluginRule rule)
        {
            ArgumentNullException.ThrowIfNull(rule);
            if (rule.Defaults.ValueKind != JsonValueKind.Undefined) rule.Validate(rule.Defaults);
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

    }
}
