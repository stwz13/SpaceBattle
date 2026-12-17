namespace SpaceBattle.Lib;

public interface IPluginCommandRegistration
{
    void RegisterCommand(string key, Func<IGamePluginServices, object[], ICommand> create);
}
