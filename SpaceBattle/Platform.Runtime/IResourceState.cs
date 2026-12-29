namespace Platform.Runtime;

internal interface IResourceState
{
    void Check(object owner);
    Task? Close(bool asynchronous, IEnumerable<object> owned);
}
