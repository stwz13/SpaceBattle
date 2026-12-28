namespace SpaceBattle.Lib;

public sealed record BattleAccess(IPlayerTokenValidator Tokens, Func<PlayerIdentity, IMessageReceiver> Receiver,
    Func<string, string, Task> Transfer, Action RequestStop);

public interface IBattleTransport : ISessionTransport<BattleAccess> { }

public interface IBattleProfile
{
    BattleSetup Prepare(IBattleBinding binding, string[] arguments, ResourceGroup resources);
}
