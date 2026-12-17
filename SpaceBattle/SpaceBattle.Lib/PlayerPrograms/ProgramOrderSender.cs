namespace SpaceBattle.Lib;

public sealed class ProgramOrderSender(Func<PlayerIdentity, IMessageReceiver> receiver, IProgramOrderMapper mapper) : ITrackedProgramOrderSender
{
    private readonly Func<PlayerIdentity, IMessageReceiver> _receiver =
        receiver ?? throw new ArgumentNullException(nameof(receiver));

    private readonly IProgramOrderMapper _mapper = mapper ?? throw new ArgumentNullException(nameof(mapper));

    public ProgramOrderSender(Func<PlayerIdentity, IMessageReceiver> receiver)
        : this(receiver ?? throw new ArgumentNullException(nameof(receiver)), LegacyProgramOrders.Mapper) { }

    public void SendOrder(PlayerIdentity player, ProgramOrder order) => _receiver(player).Receive(Write(player, order));

    public Guid? SendOrderWithReceipt(PlayerIdentity player, ProgramOrder order)
    {
        var target = _receiver(player);
        var text = Write(player, order);
        if (target is IOrderMessageReceiver tracked)
            return tracked.ReceiveWithReceipt(text);
        target.Receive(text);
        return null;
    }

    private string Write(PlayerIdentity player, ProgramOrder order) =>
        _mapper.Map(player, order).WriteFor(player);
}
