using Platform.Contracts;
using SpaceBattle.Lib;

namespace Platform.Runtime;

/// <summary>One instance owns its scope and scheduler. Disposal drains accepted work.</summary>
public sealed class SerialInstance<T, TResult> : IHandler<T, TResult>, IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly ProfileScope _scope;
    private readonly IScheduler _queue;
    private readonly int _capacity;
    private readonly string _application;
    private readonly string _id;
    private readonly TaskCompletionSource _drained = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lazy<Task> _shutdown;
    private int _pending;
    private bool _closing;

    public SerialInstance(ProfileScope process, string application, string id, IScheduler queue, int capacity)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(application);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        _queue = queue ?? throw new ArgumentNullException(nameof(queue));
        _capacity = capacity;
        _application = application;
        _id = id;
        _scope = process.OpenInstance();
        _shutdown = new(Drain);
    }

    public ValueTask<Outcome<TResult>> Execute(CallContext context, T command)
    {
        if (context.ApplicationId != _application || context.InstanceId != _id)
            return Reject(Failure.InvalidInput);
        if (!_scope.Supports<IHandler<T, TResult>>(context.CommandVersion)) return Reject(Failure.UnknownCommand);
        lock (_gate)
        {
            if (_closing || _pending >= _capacity) return Reject(Failure.Overloaded);
            var completion = new TaskCompletionSource<Outcome<TResult>>(TaskCreationOptions.RunContinuationsAsynchronously);
            _queue.Add(new DispatchCommand(() => Invoke(context, command, completion)));
            if (++_pending == 1) Schedule();
            return new(completion.Task);
        }
    }

    private static ValueTask<Outcome<TResult>> Reject(Failure reason) =>
        ValueTask.FromResult<Outcome<TResult>>(new Outcome<TResult>.Rejected(reason));

    private void Schedule()
    {
        var next = _queue.Select();
        ThreadPool.UnsafeQueueUserWorkItem(static item => item.Execute(), next, preferLocal: false);
    }

    private async Task Invoke(CallContext context, T command, TaskCompletionSource<Outcome<TResult>> completion)
    {
        try
        {
            context.Cancellation.ThrowIfCancellationRequested();
            Outcome<TResult> outcome;
            await using (var call = await _scope.OpenCallAsync().ConfigureAwait(false))
                outcome = await call.Get<IHandler<T, TResult>>(context.CommandVersion).Execute(context, command).ConfigureAwait(false);
            completion.SetResult(outcome);
        }
        catch (OperationCanceledException) when (context.Cancellation.IsCancellationRequested)
        {
            completion.SetResult(new Outcome<TResult>.Rejected(Failure.Canceled));
        }
        catch (Exception error) { completion.SetException(error); }
        finally
        {
            lock (_gate)
            {
                if (--_pending != 0) Schedule();
                else if (_closing) _drained.TrySetResult();
            }
        }
    }

    public ValueTask DisposeAsync() => new(_shutdown.Value);

    private async Task Drain()
    {
        lock (_gate)
        {
            if (!_closing)
            {
                _closing = true;
                if (_pending == 0) _drained.TrySetResult();
            }
        }
        await _drained.Task.ConfigureAwait(false);
        await _scope.DisposeAsync().ConfigureAwait(false);
    }
}
