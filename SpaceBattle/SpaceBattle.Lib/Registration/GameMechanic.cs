namespace SpaceBattle.Lib;

public sealed class GameMechanic(Action<IGamePluginRegistration> configure) : IGamePlugin
{
    private readonly Action<IGamePluginRegistration> _configure = configure ?? throw new ArgumentNullException(nameof(configure));

    public void Configure(IGamePluginRegistration registration) => _configure(registration);
}
