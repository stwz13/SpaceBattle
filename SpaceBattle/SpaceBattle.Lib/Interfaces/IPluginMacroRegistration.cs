namespace SpaceBattle.Lib;

public interface IPluginMacroRegistration
{
    void RegisterMacro(GamePluginMacro macro);
    void RegisterMacroStep(GamePluginMacro macro, string key, Func<IGamePluginServices, object[], ICommand> create);
    void RegisterMacroStep(GamePluginMacro macro, string key, Func<IGamePluginServices, object[], ICommand> create,
        string? after, string? before);
    void RequireCommand(GamePluginMacro command);
}
