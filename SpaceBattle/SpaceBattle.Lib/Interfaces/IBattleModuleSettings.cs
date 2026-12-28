namespace SpaceBattle.Lib;

public interface IBattleModuleSettings
{
    T? Read<T>(string name) where T : class;
}
