namespace Platform.Contracts;

public interface IInstanceTransfer
{
    Task<TransferReceipt> TransferAsync(Guid request, string destination);
}
