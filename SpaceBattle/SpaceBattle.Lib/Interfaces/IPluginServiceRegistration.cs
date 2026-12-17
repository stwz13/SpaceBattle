namespace SpaceBattle.Lib;

public interface IPluginServiceRegistration
{
    void RegisterService<T>(GamePluginService<T> service, Func<IGamePluginServices, T> create) where T : class;
    void RegisterDependency<T>(string key, Func<IGamePluginServices, object[], T> resolve) where T : notnull;
}
