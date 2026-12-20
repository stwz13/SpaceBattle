using ICommand = Platform.Runtime.ICommand;
using App;
using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

internal static class GameSnapshotExtensions
{
    internal const string PrepareKey = "Serialization.PrepareExtensions";
    public static string RestoreKey(string name) => "Serialization.RestoreExtension." + name;
    internal static string RestorePriorityKey(string name) => "Serialization.RestorePriority." + name;

    public static JsonObject? Save(IGame game) => game is IManagedGame managed
        ? ScopeExecution.InScope(managed.Scope, () =>
            Ioc.Resolve<GameSnapshotExtensionWriters>(SerializationDependencies.ExtensionWriters).Capture())
        : null;

    public static void Restore(IGame game, JsonObject? extensions, ICommandReceiver afterItems)
    {
        if (extensions is null) return;
        if (extensions.ContainsKey("actionRules") && !extensions.ContainsKey("gamePlugins"))
            throw new FormatException("The saved game is missing its rule library configuration.");
        if (game is not IManagedGame managed) throw new FormatException("Snapshot extensions require a game scope.");
        using var scope = managed.Scope.Enter();
        IoCRegistrar.Register(SerializationDependencies.AfterRestoreItems, _ => afterItems);
        if (ScopeExecution.TryResolve<Action<JsonObject>>(PrepareKey, out var prepare))
        {
            extensions = extensions.DeepClone().AsObject();
            prepare(extensions);
        }
        var registered = TransactionScopeBindings.Inherited().SelectMany(scope => scope.Keys).ToHashSet(StringComparer.Ordinal);
        foreach (var extension in extensions.Where(section => SnapshotSection.CanRead(section, registered))
                     .OrderBy(section => Priority(section.Key, registered)).ToArray())
            Ioc.Resolve<ICommand>(RestoreKey(extension.Key), extension.Value!).Execute();
    }

    private static int Priority(string name, HashSet<string> registered)
    {
        var key = RestorePriorityKey(name);
        return registered.Contains(key) ? Ioc.Resolve<int>(key) : 0;
    }
}
