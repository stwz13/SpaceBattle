namespace Platform.Runtime;

internal sealed class ActiveResources : IResourceState
{
    public void Check(object owner) { }

    public Task? Close(bool asynchronous, IEnumerable<object> owned)
    {
        if (!asynchronous && owned.Any(item => item is not IDisposable))
            throw new InvalidOperationException("Async resources require DisposeAsync.");
        return null;
    }
}
