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

    internal static IGameScope Enable(GameScope game)
    {
        var scope = new GamePluginScope(game);
        IoCRegistrar.Register(Scope, _ => scope);
        IoCRegistrar.Register(TickCompleted, _ => (Action)scope.CompleteTick);
        RegisterIoCDependencyGameSnapshotExtension.RegisterSave(SnapshotSection, () => SaveNames(scope.PackageNames()));
        RegisterIoCDependencyGameSnapshotExtension.RegisterSave(PendingSection, () => SaveNames(scope.PendingNames()));
        RegisterIoCDependencyGameSnapshotExtension.RegisterSave(StateSection, scope.CaptureState);
        return scope;
    }

    public static void Activate(GamePluginPackage package)
    {
        ArgumentNullException.ThrowIfNull(package);
        Ioc.Resolve<GamePluginScope>(Scope).Add(package);
    }

    public static void RegisterRestore(Func<string, GamePluginPackage> load)
    {
        ArgumentNullException.ThrowIfNull(load);
        RegisterIoCDependencyGameSnapshotExtension.RegisterRestore(SnapshotSection, node => new CallbackCommand(() =>
            Ioc.Resolve<GamePluginScope>(Scope).Install(ReadPackages(node, load))), priority: -1);
        RegisterIoCDependencyGameSnapshotExtension.RegisterRestore(PendingSection, node => new CallbackCommand(() =>
            Ioc.Resolve<GamePluginScope>(Scope).Stage(ReadPackages(node, load))));
        RegisterIoCDependencyGameSnapshotExtension.RegisterRestore(StateSection, node => new CallbackCommand(() =>
            Ioc.Resolve<GamePluginScope>(Scope).ScheduleRestore(node.AsObject(),
                Ioc.Resolve<ICommandReceiver>(SerializationDependencies.AfterRestoreItems))));
    }

    private static JsonNode? SaveNames(string[] names) => names.Length == 0 ? null : JsonSerializer.SerializeToNode(names);

    private static GamePluginPackage[] ReadPackages(JsonNode node, Func<string, GamePluginPackage> load)
    {
        var names = node.Deserialize<string[]>();
        if (names is null || names.Length == 0 || names.Any(string.IsNullOrWhiteSpace)
            || names.Distinct(StringComparer.Ordinal).Count() != names.Length)
            throw new FormatException("Invalid game plugin package list.");
        return names.Select(load).ToArray();
    }
}
