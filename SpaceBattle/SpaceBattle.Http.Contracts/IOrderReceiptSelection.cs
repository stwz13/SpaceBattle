using SpaceBattle.Lib;

namespace SpaceBattle.Http;

public interface IOrderReceiptSelection
{
    bool Tracks(IMessage message);
}
