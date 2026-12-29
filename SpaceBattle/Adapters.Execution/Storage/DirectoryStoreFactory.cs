using Adapters.Execution;

public sealed class DirectoryStoreFactory(Platform.Contracts.IJournalCodec[] codecs) : IJournalStoreFactory
{
    public IEnumerable<string> Schemes => [Uri.UriSchemeFile];
    public IJournalStore Open(string location) => codecs.SingleOrDefault() is { } codec
        ? new FileStore(location, codec) : new FileStore(location);
}
