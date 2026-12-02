using System.Text.Json;
using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

public sealed class ProgramOrderSender(Func<PlayerIdentity, IMessageReceiver> receiver) : ITrackedProgramOrderSender
{
    private readonly Func<PlayerIdentity, IMessageReceiver> _receiver =
        receiver ?? throw new ArgumentNullException(nameof(receiver));

    private static readonly JsonSerializerOptions MessageJson = new(JsonSerializerOptions.Web)
    {
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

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

    internal static string Write(PlayerIdentity player, ProgramOrder order) => JsonSerializer.Serialize(
        new { gameId = player.GameId, command = FleetOrderCommand.Name, args = order }, MessageJson);
}
