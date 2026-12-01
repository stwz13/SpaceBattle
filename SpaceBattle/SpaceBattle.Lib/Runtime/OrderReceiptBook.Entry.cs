using System.Text.Json.Serialization;

namespace SpaceBattle.Lib;

public sealed partial class OrderReceiptBook
{
    private sealed record Entry(string GameId, string PlayerId, OrderReceipt Receipt, long CreatedAt);
}
