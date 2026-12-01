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

    public static void Restore(IGame game, JsonObject snapshot)
    {
        if (snapshot["extensions"] is not JsonObject extensions) return;
        if (game is not IManagedGame managed) throw new FormatException("Snapshot extensions require a game scope.");
        using var scope = managed.Scope.Enter();
        var receiver = new CommandReceiver(command => game.Post(new TransientGameCommand(command)));
        IoCRegistrar.Register(SerializationDependencies.AfterRestoreItems, _ => receiver);
        foreach (var extension in extensions.OrderBy(section => section.Key != ActionRules))
            Ioc.Resolve<ICommand>(RestoreKey(extension.Key), extension.Value!).Execute();
    }
}
