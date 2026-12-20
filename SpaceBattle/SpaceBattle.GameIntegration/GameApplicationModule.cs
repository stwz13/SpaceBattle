using Platform.Contracts;
using SpaceBattle.Lib;

namespace SpaceBattle.Modules;

/// <summary>Adapts existing game exports to the platform module contract.</summary>
internal sealed class GameApplicationModule : IApplicationModule
{
    private readonly Func<IGamePlugin>[] _factories;

    public GameApplicationModule(string id, IEnumerable<Func<IGamePlugin>> factories)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentNullException.ThrowIfNull(factories);
        Id = "game.legacy." + id;
        _factories = factories.ToArray();
    }

    public string Id { get; }
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration) =>
        registration.ProvideFactory<IGamePluginSource, GamePluginSource>(() => new GamePluginSource(_factories),
            Lifetime.Process, multiple: true);

    private sealed class GamePluginSource(Func<IGamePlugin>[] factories) : IGamePluginSource
    {
        public IEnumerable<IGamePlugin> Create() => factories.Select(factory => factory());
    }
}
