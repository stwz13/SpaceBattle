namespace SpaceBattle.Lib;

public sealed class ServerApplication(IGameSession session, IPlayerTokenValidator tokens,
    Func<PlayerIdentity, IMessageReceiver> receiver) : IServerApplication, IGameIdAdmission
{
    private readonly IGameSession _session = session ?? throw new ArgumentNullException(nameof(session));
    private readonly Func<PlayerIdentity, IMessageReceiver> _receiver = receiver ?? throw new ArgumentNullException(nameof(receiver));
    public IPlayerTokenValidator Tokens { get; } = tokens ?? throw new ArgumentNullException(nameof(tokens));
    public IGameRuntime Runtime => _session.Runtime;
    public ISnapshotStore Store => _session.Store;
    public string? Denial(string gameId) => _session.Denial(gameId);
    public IMessageReceiver Receiver(PlayerIdentity player) => _receiver(player);
    public Task Start() => _session.Start();
    public Task Stop() => _session.Stop();
}
