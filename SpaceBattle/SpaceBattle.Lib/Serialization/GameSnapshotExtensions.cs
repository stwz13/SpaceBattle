using App;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal static class GameSnapshotExtensions
{
    internal const string ActionRules = "actionRules";
    public static string RestoreKey(string name) => "Serialization.RestoreExtension." + name;

    public static JsonObject? Save(IGame game) => game is IManagedGame managed
        ? ScopeExecution.InScope(managed.Scope, () =>
            Ioc.Resolve<GameSnapshotExtensionWriters>(SerializationDependencies.ExtensionWriters).Capture())
        : null;

    public static void Restore(IGame game, JsonObject? extensions, ICommandReceiver afterItems)
    {
        if (extensions is null) return;
        if (game is not IManagedGame managed) throw new FormatException("Snapshot extensions require a game scope.");
        using var scope = managed.Scope.Enter();
        IoCRegistrar.Register(SerializationDependencies.AfterRestoreItems, _ => afterItems);
        foreach (var extension in extensions.OrderBy(section => section.Key != ActionRules))
            Ioc.Resolve<ICommand>(RestoreKey(extension.Key), extension.Value!).Execute();
    }
}
