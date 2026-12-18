namespace Platform.Runtime;

internal sealed class ScopeResources
{
    private readonly Stack<object> _owned = [];
    private readonly object _gate = new();
    private TaskCompletionSource? _closed;
    public bool Closing => Volatile.Read(ref _closed) is not null;

    public void Own(object value)
    {
        if (value is IDisposable or IAsyncDisposable) _owned.Push(value);
    }

    public Task Close(bool asynchronous)
    {
        TaskCompletionSource completion;
        lock (_gate)
        {
            if (_closed is not null)
            {
                if (!asynchronous && !_closed.Task.IsCompleted)
                    throw new InvalidOperationException("Await DisposeAsync to finish closing.");
                return _closed.Task;
            }
            if (!asynchronous && _owned.Any(item => item is not IDisposable))
                throw new InvalidOperationException("Async resources require DisposeAsync.");
            completion = _closed = new(TaskCreationOptions.RunContinuationsAsynchronously);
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
