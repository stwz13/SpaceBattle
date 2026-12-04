namespace SpaceBattle.Lib;

/// <summary>A service exposed by the host for replacement in a game's scope.</summary>
public sealed class GamePluginService<T> where T : class
{
    internal GamePluginService(string key) => Key = key;
    public string Key { get; }
}
