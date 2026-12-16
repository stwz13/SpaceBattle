namespace SpaceBattle.Http;

internal interface IIncomingTransfers
{
    Task Prepare(Guid id, PeerPreparation preparation);
    bool Commit(Guid id, PeerMessage[] messages);
    bool Abort(Guid id);
    void Send(PeerMessage message);
    void Forget(Guid id);
}
