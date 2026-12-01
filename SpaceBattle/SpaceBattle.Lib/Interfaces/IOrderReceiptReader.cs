namespace SpaceBattle.Lib;

public interface IOrderReceiptReader
{
    OrderReceipt? Find(PlayerIdentity player, Guid id);
}
