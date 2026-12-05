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
    internal const string PhaseCommands = "GamePlugins.PhaseCommands";
    internal const string CanActivateMechanics = "GamePlugins.CanActivateMechanics";
    internal const string ActionPolicy = "GamePlugins.AllowsAction";
    internal const string CreateKindPolicy = "GamePlugins.CanCreateKind";

    internal static IGameScope Enable(GameScope game)
    {
        var scope = new GamePluginScope(game);
        IoCRegistrar.Register(Scope, _ => scope);
        IoCRegistrar.Register(TickCompleted, _ => (Action)scope.CompleteTick);
        IoCRegistrar.Register(PhaseCommands, _ => Array.Empty<string>().ToLookup(key => key));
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

    public static void AddBuiltIn(IGamePlugin mechanic)
    {
        ArgumentNullException.ThrowIfNull(mechanic);
        Current.AddBuiltIn(mechanic);
    }

    internal static GamePluginScope Current => Ioc.Resolve<GamePluginScope>(Scope);

    public static void ExecutePhase(string phase, params object[] arguments)
    {
        var commands = Ioc.Resolve<ILookup<string, string>>(PhaseCommands)[phase];
        foreach (var key in commands)
            Ioc.Resolve<ICommand>(key, arguments).Execute();
    }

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
        RegisterIoCDependencyGameSnapshotExtension.RegisterRestore(SnapshotSection, node => new CallbackCommand(() =>
        {
            var scope = Current;
            var document = node as JsonObject;
            var rules = scope.Rules;
            var plan = prepare is not null && rules is not null && (rules.Plugins.Count > 0 || rules.AvailableActions is not null)
                ? prepare(rules) : null;
            var packages = ReadPackages(node, load, plan);
            scope.Install(packages, plan);
            if (document?["rules"] is JsonObject legacy)
                scope.ScheduleRestore(legacy, Ioc.Resolve<ICommandReceiver>(SerializationDependencies.AfterRestoreItems));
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
            scope.Stage(ReadPackages(node, load, plan), plan);
        }));
    }

    internal static void RegisterStateRestore()
    {
        RegisterIoCDependencyGameSnapshotExtension.RegisterRestore(StateSection, node => new CallbackCommand(() =>
            Current.ScheduleRestore(node.AsObject(),
                Ioc.Resolve<ICommandReceiver>(SerializationDependencies.AfterRestoreItems))));
    }

    private static GamePluginPackage[] ReadPackages(JsonNode node, Func<string, GamePluginPackage> load, GameRulePlan? plan)
    {
        var names = (node is JsonObject document ? document["packages"] : node)?.Deserialize<string[]>();
        if (names is null || names.Any(string.IsNullOrWhiteSpace)
            || names.Distinct(StringComparer.Ordinal).Count() != names.Length
            || (names.Length == 0 && plan?.AvailableActions is null))
            throw new FormatException("Invalid game plugin package list.");
        return names.Select(load).ToArray();
    }
}
