namespace SpaceBattle.Lib;

/// <summary>A typed service key for a game's scope.</summary>
public sealed class GamePluginService<T> where T : class
{
    private static readonly PluginServiceAliasAttribute[] Aliases = PluginServiceAliasAttribute.For(typeof(T));

    internal GamePluginService(string key, bool shared = false)
    {
        Key = key;
        Shared = shared;
    }
    public string Key { get; }
    internal bool Shared { get; }
    internal IReadOnlyList<(string Key, Type Type)> Inputs { get; private init; } = [];

    public GamePluginService<T> Using<TInput>(GamePluginService<TInput> input) where TInput : class
    {
        ArgumentNullException.ThrowIfNull(input);
        return new(Key, Shared)
        {
            AlternateKey = AlternateKey,
            Inputs = [.. Inputs, (input.Key, typeof(TInput))]
        };
    }
    internal string? AlternateKey { get; private init; }

    /// <summary>Declares a plugin-owned service with one instance per game and factory.</summary>
    public static GamePluginService<T> Declare(string key) => Create(key, shared: true);

    /// <summary>Runs the factory on each resolution.</summary>
    public static GamePluginService<T> DeclareTransient(string key) => Create(key, shared: false);

    private static GamePluginService<T> Create(string key, bool shared)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(key);
        var export = Aliases.SingleOrDefault(entry => entry.Key == key || entry.Alias == key);
        var canonical = export?.Key ?? key;
        if (!canonical.StartsWith("Plugins.", StringComparison.Ordinal) || canonical.Length == "Plugins.".Length
            || canonical != canonical.Trim() || export is not null && export.Shared != shared)
            throw new ArgumentException("Expected a service under 'Plugins.' with its declared lifetime.", nameof(key));
        return new GamePluginService<T>(key, shared)
        {
            AlternateKey = export?.Alias == key ? canonical : export?.Alias
        };
    }
}
