namespace SpaceBattle.Lib;

public interface IServerModuleSettings
{
    T? Read<T>(string name) where T : class;
}
