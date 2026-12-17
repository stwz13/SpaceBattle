namespace SpaceBattle.Http;

internal interface ITransferRouteStore
{
    IReadOnlyDictionary<string, TransferRoute> Load();
    void Save(string id, TransferRoute? route);
}
