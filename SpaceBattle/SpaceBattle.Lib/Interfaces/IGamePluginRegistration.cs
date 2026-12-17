using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

// Retain the original method slots for already compiled plugins.
public interface IGamePluginRegistration :
    IPluginCommandRegistration,
    IPluginServiceRegistration,
    IPluginSnapshotRegistration,
    IPluginMacroRegistration,
    IPluginLifecycleRegistration,
    IPluginItemRegistration,
    IPluginRuleRegistration,
    IPluginCodeGenerationRegistration
{
    System.Text.Json.JsonElement ServerSettings { get; }
    new void RegisterCommand(string key, Func<IGamePluginServices, object[], ICommand> create);
    /// <summary>Registers a factory for a service published by the server, resolved in the game scope.</summary>
    new void RegisterService<T>(GamePluginService<T> service, Func<IGamePluginServices, T> create) where T : class;
    new void RegisterSnapshotSection(string name, Func<IGamePluginServices, JsonNode?> save,
        Action<IGamePluginServices, JsonNode> restore);
    new void RegisterMacro(GamePluginMacro macro);
    new void RegisterMacroStep(GamePluginMacro macro, string key, Func<IGamePluginServices, object[], ICommand> create);
    new void RegisterMacroStep(GamePluginMacro macro, string key, Func<IGamePluginServices, object[], ICommand> create,
        string? after, string? before);
    void RequireDependency(string key);
    void RequireDependency<T>(string key) where T : notnull => RequireDependency(key);
    void RequireDependency<T>(GamePluginService<T> service) where T : class =>
        RequireDependency<T>(service.Key);

    new void RegisterLifecycle(Func<IGamePluginServices, IGameMechanicLifecycle> create);
    new void ActivateAfterTick();
    new void RegisterItemKind(GamePluginItemKind kind);
    new void RegisterItemProperties(string kind, params string[] properties);
    new void RegisterInitialization(Action<IGamePluginServices> initialize);
    new void RegisterRuleParameter(GamePluginRule rule);
    new void RegisterAction(GamePluginAction action);
    new void RequireGameStart();
    new void RunTick(GamePluginMacro tick, Func<IGamePluginServices, object[]> arguments,
        Func<IGamePluginServices, bool>? shouldRun = null);
    new void RequireCommand(GamePluginMacro command);
    new void RegisterDependency<T>(string key, Func<IGamePluginServices, object[], T> resolve) where T : notnull;
    new void RegisterPropertyWriter<TView>(string property,
        Func<IGamePluginServices, IGameItem, object, ICommand, ICommand> write);
    new void RegisterGeneratedCommands(params Type[] commands);
    new void RegisterGeneratedAdapters(IEnumerable<Type> views, IEnumerable<Dependency> properties);
}
