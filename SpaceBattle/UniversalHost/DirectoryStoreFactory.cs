using Adapters.Execution;

public sealed class DirectoryStoreFactory : IJournalStoreFactory
{
    public IEnumerable<string> Schemes => [Uri.UriSchemeFile];
    public IJournalStore Open(string location) => new FileStore(location);
}
