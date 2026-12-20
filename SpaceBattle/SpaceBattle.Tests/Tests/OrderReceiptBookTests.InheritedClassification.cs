using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class OrderReceiptBookTests
{
    [Fact]
    public void Receipt_Retains_The_Default_Classification_Of_A_Derived_Exception()
    {
        var receipts = new OrderReceiptBook(1, TimeSpan.FromMinutes(1), new ReceiptClock());
        var owner = new PlayerIdentity("p1", "match", false);
        var order = receipts.Begin(owner);
        receipts.Start(order);
        receipts.Complete(order, new ObjectDisposedException("resources"));

        Assert.Equal(new OrderReceipt(order, OrderExecutionStatus.Failed, "operation_failed"),
            receipts.Find(owner, order));
    }
}
