using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class OrderReceiptBookTests
{
    [Fact]
    public void Capacity_Released_By_Expiry_Or_An_Order_That_Was_Not_Accepted()
    {
        var clock = new ReceiptClock();
        var owner = new PlayerIdentity("p1", "match", false);
        IOrderReceiptBook receipts = new OrderReceiptBook(1, TimeSpan.FromMinutes(1), clock);
        var first = receipts.Begin(owner);
        Assert.Throws<ServerOverloadedException>(() => receipts.Begin(owner));
        clock.Advance();
        var second = receipts.Begin(owner);
        Assert.Null(receipts.Find(owner, first));
        receipts.Abandon(second);
        Assert.Null(receipts.Find(owner, second));
        var third = receipts.Begin(owner);
        receipts.Complete(third, null);
        var fourth = receipts.Begin(owner);
        Assert.Null(receipts.Find(owner, third));
        clock.Advance();
        Assert.Null(receipts.Find(owner, fourth));
    }

    [Fact]
    public void Closing_A_Battle_Rejects_Only_Pending_Orders_For_That_Battle()
    {
        var owner = new PlayerIdentity("p1", "match", false);
        var elsewhere = owner with { GameId = "other" };
        IOrderReceiptBook receipts = new OrderReceiptBook(6, TimeSpan.FromMinutes(1), new ReceiptClock());
        var pending = receipts.Begin(owner);
        var running = receipts.Begin(owner);
        var executed = receipts.Begin(owner);
        var other = receipts.Begin(elsewhere);
        var missingTarget = receipts.Begin(owner);
        var invalidState = receipts.Begin(owner);
        receipts.Start(running);
        receipts.Complete(executed, null);
        receipts.Complete(missingTarget, new KeyNotFoundException());
        receipts.Complete(invalidState, new InvalidOperationException());
        receipts.CloseGame(owner.GameId);
        receipts.Complete(pending, null);
        Assert.Equal(new OrderReceipt(pending, OrderExecutionStatus.Rejected, "battle_finished"), receipts.Find(owner, pending));
        Assert.Equal(OrderExecutionStatus.Running, receipts.Find(owner, running)!.Status);
        Assert.Equal(OrderExecutionStatus.Executed, receipts.Find(owner, executed)!.Status);
        Assert.Equal(OrderExecutionStatus.Queued, receipts.Find(elsewhere, other)!.Status);
        Assert.Equal("resource_not_found", receipts.Find(owner, missingTarget)!.Reason);
        Assert.Equal("operation_failed", receipts.Find(owner, invalidState)!.Reason);
    }
}
