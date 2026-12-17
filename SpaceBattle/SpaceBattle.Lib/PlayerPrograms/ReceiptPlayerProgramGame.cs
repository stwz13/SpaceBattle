namespace SpaceBattle.Lib;

public sealed class ReceiptPlayerProgramGame : ITrackedPlayerProgramGame
{
    private readonly IPlayerProgramGame _game;
    private readonly ITrackedProgramOrderSender _orders;

    public ReceiptPlayerProgramGame(IPlayerProgramGame game, Func<PlayerIdentity, IMessageReceiver> receiver,
        IProgramOrderMapper mapper)
    {
        _game = game ?? throw new ArgumentNullException(nameof(game));
        _orders = new ProgramOrderSender(receiver, mapper);
    }

    public ReceiptPlayerProgramGame(IPlayerProgramGame game, Func<PlayerIdentity, IMessageReceiver> receiver)
    {
        _game = game ?? throw new ArgumentNullException(nameof(game));
        ArgumentNullException.ThrowIfNull(receiver);
        _orders = new LegacyReceiptSender(game, receiver, LegacyProgramOrders.Mapper);
    }

    public Task<ProgramTurn> ReadTurn(PlayerIdentity player, CancellationToken cancellationToken) =>
        _game.ReadTurn(player, cancellationToken);

    public void SendOrder(PlayerIdentity player, ProgramOrder order) => _orders.SendOrder(player, order);

    public Guid? SendOrderWithReceipt(PlayerIdentity player, ProgramOrder order) =>
        _orders.SendOrderWithReceipt(player, order);

    private sealed class LegacyReceiptSender(IPlayerProgramGame game, Func<PlayerIdentity, IMessageReceiver> receiver,
        IProgramOrderMapper mapper) : ITrackedProgramOrderSender
    {
        public void SendOrder(PlayerIdentity player, ProgramOrder order) => game.SendOrder(player, order);

        public Guid? SendOrderWithReceipt(PlayerIdentity player, ProgramOrder order)
        {
            if (receiver(player) is IOrderMessageReceiver tracked)
                return tracked.ReceiveWithReceipt(mapper.Map(player, order).WriteFor(player));
            game.SendOrder(player, order);
            return null;
        }
    }
}
