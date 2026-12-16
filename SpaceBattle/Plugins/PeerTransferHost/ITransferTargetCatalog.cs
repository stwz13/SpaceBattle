namespace SpaceBattle.Http;

internal interface ITransferTargetCatalog
{
    IReadOnlyList<TransferTarget> List();
}
