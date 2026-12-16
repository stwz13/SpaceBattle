namespace SpaceBattle.Http;

internal interface IPeerTransferKey
{
    bool Accepts(string authorization);
}
