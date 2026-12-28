namespace SpaceBattle.Lib;

public interface IBattleApplication
{
    IGameRuntime Runtime { get; }
    IPlayerTokenValidator Tokens { get; }
    ISnapshotStore Store { get; }
    IMessageReceiver Receiver(PlayerIdentity player);
    Task Start();
    Task Stop();
}
