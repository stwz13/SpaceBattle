namespace SpaceBattle.Lib;

public interface IPluginItemRegistration
{
    void RegisterItemKind(GamePluginItemKind kind);
    void RegisterItemProperties(string kind, params string[] properties);
    void RegisterInitialization(Action<IGamePluginServices> initialize);
    void RegisterPropertyWriter<TView>(string property,
        Func<IGamePluginServices, IGameItem, object, ICommand, ICommand> write);
}
