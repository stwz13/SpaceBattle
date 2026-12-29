namespace SpaceBattle.Lib;

public sealed class ReceiptPlayerProgramGame(IPlayerProgramGame game, Func<PlayerIdentity, IMessageReceiver> receiver,
    IProgramOrderMapper mapper) : ITrackedPlayerProgramGame
{
    private readonly PlayerProgramGame _implementation =
        new(game ?? throw new ArgumentNullException(nameof(game)), new ProgramOrderSender(receiver, mapper));

    public Task<ProgramTurn> ReadTurn(PlayerIdentity player, CancellationToken cancellationToken) =>
        _implementation.ReadTurn(player, cancellationToken);

    public void SendOrder(PlayerIdentity player, ProgramOrder order) => _implementation.SendOrder(player, order);

    public Guid? SendOrderWithReceipt(PlayerIdentity player, ProgramOrder order) =>
        _implementation.SendOrderWithReceipt(player, order);
}
