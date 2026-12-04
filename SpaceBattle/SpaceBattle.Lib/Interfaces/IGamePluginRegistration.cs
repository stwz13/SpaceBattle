namespace SpaceBattle.Lib;

public interface IGamePluginRegistration
{
    void RegisterCommand(string key, Func<IGamePluginServices, object[], ICommand> create);
    /// <summary>Registers a factory for a service published by the server, resolved in the game scope.</summary>
    void RegisterService<T>(GamePluginService<T> service, Func<IGamePluginServices, T> create) where T : class;
    void SetTickPhases(params string[] phases);
}
