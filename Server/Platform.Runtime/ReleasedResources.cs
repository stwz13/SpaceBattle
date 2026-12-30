namespace Platform.Runtime;

internal sealed class ReleasedResources(Task completion) : IResourceState
{
    public void Check(object owner) => throw new ObjectDisposedException(owner.GetType().FullName);

    public Task Close(bool asynchronous, IEnumerable<object> owned)
    {
        if (!asynchronous && !completion.IsCompleted)
            throw new InvalidOperationException("Await DisposeAsync to finish closing.");
        return completion;
    }
}
