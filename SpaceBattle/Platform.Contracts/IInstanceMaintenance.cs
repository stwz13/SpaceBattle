namespace Platform.Contracts;

/// <summary>Checkpoint to a new file. Transfer returns the provider's receipt, not necessarily final ownership.</summary>
public interface IInstanceMaintenance
{
    Task SaveAsync(string path);
    Task<TransferReceipt> TransferAsync(Guid request, string destination);
}
