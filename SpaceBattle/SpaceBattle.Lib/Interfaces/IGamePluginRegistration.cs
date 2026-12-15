using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public interface IGamePluginRegistration
{
    System.Text.Json.JsonElement ServerSettings { get; }
    void RegisterCommand(string key, Func<IGamePluginServices, object[], ICommand> create);
    /// <summary>Registers a factory for a service published by the server, resolved in the game scope.</summary>
    void RegisterService<T>(GamePluginService<T> service, Func<IGamePluginServices, T> create) where T : class;
    void RegisterSnapshotSection(string name, Func<IGamePluginServices, JsonNode?> save,
        Action<IGamePluginServices, JsonNode> restore);
    void RegisterMacro(GamePluginMacro macro);
    void RegisterMacroStep(GamePluginMacro macro, string key, Func<IGamePluginServices, object[], ICommand> create);
    void RegisterMacroStep(GamePluginMacro macro, string key, Func<IGamePluginServices, object[], ICommand> create,
        string? after, string? before);
    void RequireDependency(string key);
    void RequireDependency<T>(string key) where T : notnull => RequireDependency(key);
    void RequireDependency<T>(GamePluginService<T> service) where T : class =>
        RequireDependency<T>(service.Key);

    void RegisterLifecycle(Func<IGamePluginServices, IGameMechanicLifecycle> create);
    void ActivateAfterTick();
    void RegisterItemKind(GamePluginItemKind kind);
    void RegisterItemProperties(string kind, params string[] properties);
    void RegisterInitialization(Action<IGamePluginServices> initialize);
    void RegisterRuleParameter(GamePluginRule rule);
    void RegisterAction(GamePluginAction action);
    void RequireGameStart();
    void RunTick(GamePluginMacro tick, Func<IGamePluginServices, object[]> arguments,
        Func<IGamePluginServices, bool>? shouldRun = null);
    void RequireCommand(GamePluginMacro command);
    void RegisterDependency<T>(string key, Func<IGamePluginServices, object[], T> resolve) where T : notnull;
    void RegisterPropertyWriter<TView>(string property,
        Func<IGamePluginServices, IGameItem, object, ICommand, ICommand> write);
    void RegisterGeneratedCommands(params Type[] commands);
    void RegisterGeneratedAdapters(IEnumerable<Type> views, IEnumerable<Dependency> properties);
}
