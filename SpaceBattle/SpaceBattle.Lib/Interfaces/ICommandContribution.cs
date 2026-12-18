namespace SpaceBattle.Lib;

public interface ICommandContribution : IGamePlugin
{
    void RegisterCommands(IPluginCommandRegistration commands);

    void IGamePlugin.Configure(IGamePluginRegistration registration) => RegisterCommands(registration);
}
