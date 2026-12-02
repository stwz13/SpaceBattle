namespace SpaceBattle.Lib;

public sealed class ReceiptPlayerProgramGame(IPlayerProgramGame game, Func<PlayerIdentity, IMessageReceiver> receiver)
    : ITrackedPlayerProgramGame
{
    private readonly IPlayerProgramGame _game = game ?? throw new ArgumentNullException(nameof(game));
    private readonly Func<PlayerIdentity, IMessageReceiver> _receiver = receiver ?? throw new ArgumentNullException(nameof(receiver));

    public Task<ProgramTurn> ReadTurn(PlayerIdentity player, CancellationToken cancellationToken) => _game.ReadTurn(player, cancellationToken);
    public void SendOrder(PlayerIdentity player, ProgramOrder order) => _game.SendOrder(player, order);

    public Guid? SendOrderWithReceipt(PlayerIdentity player, ProgramOrder order)
    {
        if (_receiver(player) is IOrderMessageReceiver tracked)
            return tracked.ReceiveWithReceipt(ProgramOrderSender.Write(player, order));
        _game.SendOrder(player, order);
        return null;
    }
}
