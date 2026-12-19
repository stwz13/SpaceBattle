using ICommand = Platform.Runtime.ICommand;
using System.Text.Json;
using System.Text.Json.Nodes;
using App;

namespace SpaceBattle.Lib;

public static class RegisterIoCDependencyGamePlugins
{
    private const string Scope = "GamePlugins.Scope";
    private const string SnapshotSection = "gamePlugins";
    private const string PendingSection = "pendingGamePlugins";
    private const string StateSection = "pluginState";
    internal const string TickPhases = "GamePlugins.TickPhases";
    internal const string TickCompleted = "GamePlugins.TickCompleted";
    public const string ActionPolicy = "GamePlugins.AllowsAction";
    internal const string CreateKindPolicy = "GamePlugins.CanCreateKind";

    internal static IGameScope Enable(GameScope game, string gameId)
    {
        var scope = new GamePluginScope(game);
        IoCRegistrar.Register(Scope, _ => scope);
        IoCRegistrar.Register(GamePluginDependencies.GameId, _ => gameId);
        IoCRegistrar.Register(GamePluginDependencies.Participants, _ => scope.Participants);
        IoCRegistrar.Register(GamePluginDependencies.Host, _ => scope.Host
            ?? throw new InvalidOperationException("The game has not been activated."));
        IoCRegistrar.Register(TickCompleted, _ => (Action)scope.CompleteTick);
        IoCRegistrar.Register(GameTickDependencies.Stop, _ => new CallbackCommand(() =>
        {
            scope.StopTick();
            scope.SuspendMechanics();
        }));
        RegisterIoCDependencyGameSnapshotExtension.RegisterSave(ModuleSnapshotAdapter.Key, scope.Versions);
        RegisterIoCDependencyGameSnapshotExtension.RegisterSave(SnapshotSection, scope.Save);
        RegisterIoCDependencyGameSnapshotExtension.RegisterSave(PendingSection, scope.SavePending);
        RegisterIoCDependencyGameSnapshotExtension.RegisterSave(StateSection, scope.CaptureState);
        return scope;
    }

    private static GamePluginScope? TryCurrent() =>
        TransactionScopeBindings.Inherited().Any(bindings => bindings.ContainsKey(Scope)) ? Ioc.Resolve<GamePluginScope>(Scope) : null;

    internal static GameActionRules? CurrentRules() => TryCurrent()?.Rules;

    internal static void SetConfiguration(GameActionRules rules, IReadOnlyList<string>? participants) =>
        TryCurrent()?.SetConfiguration(rules, participants);

    public static void Activate(GamePluginPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        Ioc.Resolve<GamePluginScope>(Scope).Add(package);
    }

    internal static GamePluginScope Current => Ioc.Resolve<GamePluginScope>(Scope);

    public static void ExecuteMacro(GamePluginMacro macro, params object[] arguments) =>
        ExecuteMacro(macro.Key, arguments);

    private static void ExecuteMacro(string key, object[] arguments) =>
        Ioc.Resolve<ICommand>(key, arguments).Execute();

    public static void Apply(GameRulePlan plan, bool running)
    {
        ArgumentNullException.ThrowIfNull(plan);
        Ioc.Resolve<GamePluginScope>(Scope).Apply(plan, running);
    }

    public static GameRuleRuntimeState ReadConfiguration()
    {
        var scope = Ioc.Resolve<GamePluginScope>(Scope);
        return new GameRuleRuntimeState(scope.Rules, scope.Participants, scope.PackageNames());
    }

    public static void RegisterRestore(Func<string, GamePluginPackage> load, Func<GameActionRules, GameRulePlan>? prepare = null)
    {
        ArgumentNullException.ThrowIfNull(load);
        IoCRegistrar.Register(GameSnapshotExtensions.PrepareKey, _ => (Action<JsonObject>)new ModuleSnapshotAdapter(load).Prepare);
        RegisterIoCDependencyGameSnapshotExtension.RegisterRestore(SnapshotSection, node => new CallbackCommand(() =>
        {
            var scope = Current;
            var rules = scope.Rules;
            var plan = rules is null ? null : prepare?.Invoke(rules);
            var packages = ReadPackages(node.AsArray(), plan);
            scope.Restore(packages, plan, pending: false);
        }), priority: -1);
        RegisterIoCDependencyGameSnapshotExtension.RegisterRestore(PendingSection, node => new CallbackCommand(() =>
        {
            var scope = Current;
            var plan = scope.ActivePlan;
            if (node is JsonObject document && document["plan"] is { } saved)
            {
                var input = Ioc.Resolve<IGameInputFacade>(GameInputDependencies.Facade);
                var rules = GameInputCompatibility.ToRules(input.ReadRules(saved.ToJsonString()));
                plan = (prepare ?? throw new FormatException("No rule library can prepare the pending configuration."))(rules);
            }
            scope.Restore(ReadPackages(node, plan), plan, pending: true);
        }));
    }

    internal static void RegisterStateRestore()
    {
        RegisterIoCDependencyGameSnapshotExtension.RegisterRestore(StateSection, node => new CallbackCommand(() =>
            Current.ScheduleRestore(node.AsObject(),
                Ioc.Resolve<ICommandReceiver>(SerializationDependencies.AfterRestoreItems))));
    }

    private static GamePluginPackage[] ReadPackages(JsonNode node, GameRulePlan? plan)
    {
        var names = (node is JsonObject document ? document["packages"] : node)?.Deserialize<string[]>();
        if (names is null || names.Any(string.IsNullOrWhiteSpace)
            || names.Distinct(StringComparer.Ordinal).Count() != names.Length
            || (names.Length == 0 && plan?.AvailableActions is null))
            throw new FormatException("Invalid game plugin package list.");
        var prepared = Ioc.Resolve<IReadOnlyDictionary<string, GamePluginPackage>>(ModuleSnapshotAdapter.Prepared);
        return names.Select(name => prepared[name]).ToArray();
    }
}
