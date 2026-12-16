using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class FleetOrderReceiptSelection : IOrderReceiptSelection
{
    public bool Tracks(IMessage message) => message.Command == FleetOrderCommand.Name;
}
