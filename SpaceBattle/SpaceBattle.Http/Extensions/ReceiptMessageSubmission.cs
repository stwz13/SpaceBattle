using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class ReceiptMessageSubmission : IHttpMessageSubmission
{
    public IResult Receive(IMessageReceiver receiver, PlayerIdentity player, string text)
    {
        if (receiver is IOrderMessageReceiver tracked)
            return BattleFeedbackEndpoints.Accepted(player.GameId, tracked.ReceiveWithReceipt(text));
        receiver.Receive(text);
        return Results.Accepted();
    }
}
