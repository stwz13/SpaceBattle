using System.Text.Json;
using App;

namespace SpaceBattle.Lib;

public static class RegisterIoCDependencyGamePlugins
{
    private const string Scope = "GamePlugins.Scope";
    private const string SnapshotSection = "gamePlugins";
    internal const string TickPhases = "GamePlugins.TickPhases";

    internal static IGameScope Enable(GameScope game)
    {
        var scope = new GamePluginScope(game);
        IoCRegistrar.Register(Scope, _ => scope);
        RegisterIoCDependencyGameSnapshotExtension.RegisterSave(SnapshotSection, () =>
        {
            var packages = scope.PackageNames();
            return packages.Length == 0 ? null : JsonSerializer.SerializeToNode(packages);
        });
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
        {
            var names = node.Deserialize<string[]>();
            if (names is null || names.Length == 0 || names.Any(string.IsNullOrWhiteSpace)
                || names.Distinct(StringComparer.Ordinal).Count() != names.Length)
                throw new FormatException("Invalid game plugin package list.");
            Ioc.Resolve<GamePluginScope>(Scope).Install(names.Select(load).ToArray());
        }));
    }
}
