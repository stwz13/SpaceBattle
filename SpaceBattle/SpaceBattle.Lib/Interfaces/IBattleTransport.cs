namespace SpaceBattle.Lib;

public sealed record BattleAccess(IPlayerTokenValidator Tokens, Func<PlayerIdentity, IMessageReceiver> Receiver,
    Func<string, string, Task> Transfer, Action RequestStop);

public interface IBattleTransport
{
    Task<IAsyncDisposable> OpenAsync(BattleAccess access, string[] arguments);
}

public interface IBattleComposition
{
    PreparedBattle Prepare(IBattleBinding binding, string[] arguments, ResourceGroup resources, Action requestStop);
}

public sealed record PreparedBattle(IServerApplication Application, Func<string, string, Task> Transfer,
    IEnumerable<IBattleTransport> Transports);
