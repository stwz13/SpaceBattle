namespace SpaceBattle.Lib;

public interface IGamePluginRegistration
{
    void RegisterCommand(string key, Func<IGamePluginServices, object[], ICommand> create);
    void SetTickPhases(params string[] phases);
}
