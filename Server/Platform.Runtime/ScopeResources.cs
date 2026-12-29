namespace Platform.Runtime;

internal sealed class ScopeResources
{
    private readonly Stack<object> _owned = [];
    private readonly object _gate = new();
    private volatile IResourceState _state = new ActiveResources();

    public void Check(object owner) => _state.Check(owner);

    public void Own(object value)
    {
        lock (_gate)
        {
            _state.Check(this);
            if (value is IDisposable or IAsyncDisposable) _owned.Push(value);
        }
    }

    public Task Close(bool asynchronous)
    {
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_state.Close(asynchronous, _owned) is { } existing) return existing;
            completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
            _state = new ReleasedResources(completion.Task);
        }
        _ = Release(asynchronous, completion);
        return completion.Task;
    }

    private async Task Release(bool asynchronous, TaskCompletionSource completion)
    {
        var errors = new List<Exception>();
        while (_owned.TryPop(out var resource))
        {
            try
            {
                if (asynchronous && resource is IAsyncDisposable asyncResource)
                    await asyncResource.DisposeAsync().ConfigureAwait(false);
                else ((IDisposable)resource).Dispose();
            }
            catch (Exception error) { errors.Add(error); }
        }
        if (errors.Count == 0) completion.SetResult();
        else completion.SetException(new AggregateException(errors));
    }
}
