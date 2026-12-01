namespace SpaceBattle.Lib;

internal sealed class OrderTrackingReceiver(IMessageReceiver inner, Func<Func<IMessage, PlayerIdentity, IMessage>, IMessageReceiver> create,
    Func<IMessage, PlayerIdentity, IMessage> authenticate, IOrderReceiptBook book) : IOrderMessageReceiver
{
    private readonly Func<Func<IMessage, PlayerIdentity, IMessage>, IMessageReceiver> _create = create ?? throw new ArgumentNullException(nameof(create));
    private readonly Func<IMessage, PlayerIdentity, IMessage> _authenticate = authenticate ?? throw new ArgumentNullException(nameof(authenticate));
    private readonly IOrderReceiptBook _book = book ?? throw new ArgumentNullException(nameof(book));

    private readonly IMessageReceiver _inner = inner ?? throw new ArgumentNullException(nameof(inner));

    public void Receive(string text) => _inner.Receive(text);

    public Guid? ReceiveWithReceipt(string text)
    {
        Guid? receipt = null;
        try { _create(Track).Receive(text); }
        catch
        {
            if (receipt is { } id) _book.Abandon(id);
            throw;
        }
        return receipt;

        IMessage Track(IMessage message, PlayerIdentity player)
        {
            var authenticated = _authenticate(message, player);
            if (message.Command != FleetOrderCommand.Name) return authenticated;
            if (authenticated is not IAuthenticatedMessage order)
                throw new InvalidOperationException("Ordering requires an authenticated message.");
            var id = _book.Begin(player);
            receipt = id;
            return new TrackedOrderMessage(order, id);
        }
    }
}
