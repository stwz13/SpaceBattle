using ICommand = Platform.Runtime.ICommand;
using System.Text.Json.Nodes;
using App;

namespace SpaceBattle.Lib;

public static class RegisterIoCDependencyGameSnapshotExtension
{
    public static void RegisterSave(string name, Func<JsonNode?> capture)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(capture);
        Ioc.Resolve<GameSnapshotExtensionWriters>(SerializationDependencies.ExtensionWriters).Add(name, capture);
    }

    public static void RegisterRestore(string name, Func<JsonNode, ICommand> restore)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ArgumentNullException.ThrowIfNull(restore);
        IoCRegistrar.Register(GameSnapshotExtensions.RestoreKey(name), args => args is [JsonNode section]
            ? restore(section) : throw new FormatException($"Expected snapshot extension '{name}'."));
    }

    internal static void RegisterRestore(string name, Func<JsonNode, ICommand> restore, int priority)
    {
        RegisterRestore(name, restore);
        IoCRegistrar.Register(GameSnapshotExtensions.RestorePriorityKey(name), _ => priority);
    }

    internal static void InitializeWriters()
    {
        var writers = new GameSnapshotExtensionWriters();
        IoCRegistrar.Register(SerializationDependencies.ExtensionWriters, _ => writers);
    }
}
