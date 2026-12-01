namespace SpaceBattle.Lib;

public interface IOrderMessageReceiver : IMessageReceiver
{
    Guid? ReceiveWithReceipt(string text);
}
