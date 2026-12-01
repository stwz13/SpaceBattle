namespace SpaceBattle.Lib;

public interface IOrderReceiptBook : IOrderReceiptReader
{
    Guid Begin(PlayerIdentity player);
    void Abandon(Guid id);
    void Start(Guid id);
    void Complete(Guid id, Exception? error);
    void CloseGame(string gameId);
}
