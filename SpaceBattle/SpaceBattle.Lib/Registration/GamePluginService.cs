namespace SpaceBattle.Lib;

/// <summary>A typed service key for a game's scope.</summary>
public sealed class GamePluginService<T> where T : class
{
    internal GamePluginService(string key, bool shared = false)
    {
        Key = key;
        Shared = shared;
    }
    public string Key { get; }
    internal bool Shared { get; private init; }

    /// <summary>Declares a plugin-owned service with one instance per game and factory.</summary>
    public static GamePluginService<T> Declare(string key) =>
        new(LegacyServiceExports.IsShared(key) ? key : Validate(key), shared: true);

    /// <summary>Runs the factory on each resolution. Only legacy exports may omit the Plugins prefix.</summary>
    public static GamePluginService<T> DeclareTransient(string key) =>
        new(LegacyServiceExports.IsTransient(key) ? key : Validate(key));

    private static string Validate(string key)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        if (!key.StartsWith("Plugins.", StringComparison.Ordinal) || key.Length == "Plugins.".Length || key != key.Trim())
            throw new ArgumentException("Plugin services must have a name under 'Plugins.'.", nameof(key));
        return key;
    }
}
