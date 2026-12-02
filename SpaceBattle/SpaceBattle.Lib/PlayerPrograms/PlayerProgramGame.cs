namespace SpaceBattle.Lib;

public sealed class PlayerProgramGame(IProgramTurnReader reader, IProgramOrderSender sender) : ITrackedPlayerProgramGame
{
    private readonly IProgramTurnReader _reader = reader ?? throw new ArgumentNullException(nameof(reader));
    private readonly IProgramOrderSender _sender = sender ?? throw new ArgumentNullException(nameof(sender));

    public PlayerProgramGame(IServerApplication server, IBattleShipClassifier fleet) : this(server, fleet, []) { }

    public PlayerProgramGame(IServerApplication server, IBattleShipClassifier fleet,
        IEnumerable<IStateSectionProvider<IReadableGameItem>> sections)
        : this(ProgramGameComposition.Reader(id => server.Runtime.Find(id), fleet, sections), new ProgramOrderSender(server.Receiver)) { }

    public Task<ProgramTurn> ReadTurn(PlayerIdentity player, CancellationToken cancellationToken) =>
        _reader.ReadTurn(player, cancellationToken);

    public void SendOrder(PlayerIdentity player, ProgramOrder order) => _sender.SendOrder(player, order);

    public Guid? SendOrderWithReceipt(PlayerIdentity player, ProgramOrder order)
    {
        if (_sender is ITrackedProgramOrderSender tracked)
            return tracked.SendOrderWithReceipt(player, order);
        _sender.SendOrder(player, order);
        return null;
    }
}
