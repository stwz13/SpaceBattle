using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public interface IGamePluginRegistration
{
    System.Text.Json.JsonElement ServerSettings { get; }
    /// <summary>Registers a factory generated from a public command with one adaptable interface parameter.</summary>
    void RegisterGeneratedCommand<TCommand>(string key, params Dependency[] dependencies) where TCommand : ICommand;
    void RegisterCommand(string key, Func<IGamePluginServices, object[], ICommand> create);
    /// <summary>Registers a factory for a service published by the server, resolved in the game scope.</summary>
    void RegisterService<T>(GamePluginService<T> service, Func<IGamePluginServices, T> create) where T : class;
    void RegisterSnapshotSection(string name, Func<IGamePluginServices, JsonNode?> save,
        Action<IGamePluginServices, JsonNode> restore);
    void RegisterPhaseCommand(string phase, string key, Func<IGamePluginServices, object[], ICommand> create);
    void RegisterLifecycle(Func<IGamePluginServices, IGameMechanicLifecycle> create);
    void ActivateAfterTick();
    void RegisterItemKind(GamePluginItemKind kind);
    void RegisterRuleParameter(GamePluginRule rule);
    void RegisterAction(GamePluginAction action);
    void RequireGameStart();
    void SetTickPhases(params string[] phases);
}
