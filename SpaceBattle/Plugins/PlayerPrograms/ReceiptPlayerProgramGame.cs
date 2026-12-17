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

    public Task<ProgramTurn> ReadTurn(PlayerIdentity player, CancellationToken cancellationToken) =>
        _game.ReadTurn(player, cancellationToken);

    public void SendOrder(PlayerIdentity player, ProgramOrder order) => _orders.SendOrder(player, order);

    public Guid? SendOrderWithReceipt(PlayerIdentity player, ProgramOrder order) =>
        _orders.SendOrderWithReceipt(player, order);
}
