namespace Adapters.Execution;

/// <summary>Process-scoped owner of resources used by stores opened for its URI schemes.</summary>
public interface IJournalStoreFactory
{
    IEnumerable<string> Schemes { get; }
    IJournalStore Open(string location);
}
