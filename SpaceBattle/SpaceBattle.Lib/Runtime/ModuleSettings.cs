namespace SpaceBattle.Lib;

public sealed class ModuleSettings<T>(string name, T value, IBattleModuleSettings? fallback = null)
    : IBattleModuleSettings where T : class
{
    public TResult? Read<TResult>(string key) where TResult : class =>
        string.Equals(name, key, StringComparison.OrdinalIgnoreCase)
            ? value as TResult
            : fallback?.Read<TResult>(key);
}
