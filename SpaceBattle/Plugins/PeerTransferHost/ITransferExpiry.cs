namespace SpaceBattle.Http;

internal interface ITransferExpiry
{
    void Expire();
    void AbortPending();
}
