using Platform.Contracts;

namespace Platform.Runtime;

/// <summary>One instance owns its scope and scheduler. Disposal drains accepted work.</summary>
public sealed class SerialInstance<T, TResult> : IHandler<T, TResult>, IAsyncDisposable
{
    private readonly object _gate = new();
    private readonly ProfileScope _scope;
    private readonly IScheduler _queue;
    private readonly Func<ICommand, bool> _dispatch;
    private readonly int _capacity;
    private readonly string _application;
    private readonly string _id;
    private readonly TaskCompletionSource _drained = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private readonly Lazy<Task> _shutdown;
    private readonly HashSet<TaskCompletionSource<Outcome<TResult>>> _waiting = [];
    private int _pending;
    private bool _closing;

    public SerialInstance(ProfileScope process, string application, string id, IScheduler queue, int capacity)
        : this(process, application, id, queue, capacity, QueueOnThreadPool) { }

    /// <summary>Dispatch must queue the selected command asynchronously or return false on refusal.</summary>
    public SerialInstance(ProfileScope process, string application, string id, IScheduler queue, int capacity,
        Func<ICommand, bool> dispatch)
        : this(application, id, queue, capacity, dispatch, Open(process, application, id, queue, capacity, dispatch)) { }

    private static readonly Func<ICommand, bool> QueueOnThreadPool = static command =>
        ThreadPool.UnsafeQueueUserWorkItem(static item => item.Execute(), command, preferLocal: false);

    private static ProfileScope Open(ProfileScope process, string application, string id, IScheduler queue, int capacity,
        Func<ICommand, bool> dispatch)
    {
        ArgumentNullException.ThrowIfNull(dispatch);
        Validate(process, application, id, queue, capacity, null);
        return process.OpenInstance();
    }

    public static async ValueTask<SerialInstance<T, TResult>> CreateAsync(ProfileScope process,
        string application, string id, IScheduler queue, int capacity, int? requiredVersion = null)
    {
        Validate(process, application, id, queue, capacity, requiredVersion);
        return new(application, id, queue, capacity, QueueOnThreadPool, await process.OpenInstanceAsync().ConfigureAwait(false));
    }

    private static void Validate(ProfileScope process, string application, string id, IScheduler queue,
        int capacity, int? requiredVersion)
    {
        ArgumentNullException.ThrowIfNull(process);
        ArgumentNullException.ThrowIfNull(queue);
        ArgumentException.ThrowIfNullOrWhiteSpace(application);
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(capacity);
        process.RequireEntry<IHandler<T, TResult>>(requiredVersion, application);
    }

    private SerialInstance(string application, string id, IScheduler queue, int capacity,
        Func<ICommand, bool> dispatch, ProfileScope scope)
    {
        _dispatch = dispatch;
        _queue = queue;
        _capacity = capacity;
        _application = application;
        _id = id;
        _scope = scope;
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
            _waiting.Add(completion);
            _pending++;
            try
            {
                _queue.Add(new DispatchCommand(() => Invoke(context, command, completion)));
                if (_pending == 1) Schedule();
            }
            catch (Exception error)
            {
                _waiting.Remove(completion);
                _pending--;
                FailScheduler(error);
                throw;
            }
            return new(completion.Task);
        }
    }

    private static ValueTask<Outcome<TResult>> Reject(Failure reason) =>
        ValueTask.FromResult<Outcome<TResult>>(new Outcome<TResult>.Rejected(reason));

    private void Schedule()
    {
        var next = _queue.Select();
        if (!_dispatch(next))
            throw new InvalidOperationException("Dispatch failed.");
    }

    // Add and Select may have mutated the scheduler before throwing. Never reuse it.
    private void FailScheduler(Exception error)
    {
        _closing = true;
        foreach (var item in _waiting) item.TrySetException(error);
        _pending -= _waiting.Count;
        _waiting.Clear();
        if (_pending == 0) _drained.TrySetResult();
    }

    private async Task Invoke(CallContext context, T command, TaskCompletionSource<Outcome<TResult>> completion)
    {
        lock (_gate)
        {
            if (!_waiting.Remove(completion)) return;
        }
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
                if (--_pending != 0)
                {
                    try { Schedule(); }
                    catch (Exception error) { FailScheduler(error); }
                }
                else if (_closing) _drained.TrySetResult();
            }
        }
    }

    public ValueTask DisposeAsync() => new(_shutdown.Value);

    private async Task Drain()
    {
        lock (_gate)
        {
            _closing = true;
            if (_pending == 0) _drained.TrySetResult();
        }
        await _drained.Task.ConfigureAwait(false);
        await _scope.DisposeAsync().ConfigureAwait(false);
    }
}
