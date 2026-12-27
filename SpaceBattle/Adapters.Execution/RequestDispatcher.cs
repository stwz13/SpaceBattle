using Platform.Contracts;
using System.Diagnostics;

namespace Adapters.Execution;

internal sealed class RequestDispatcher : IEndpoint, IAsyncDisposable
{
    private readonly JournalAccess _journalAccess;
    private readonly OperationExecutor _executor;
    private readonly JournalRecovery _recovery;
    private readonly ExecutionObserver _observer;
    private readonly int _capacity;
    private readonly IArgumentDecoder _arguments;
    private readonly ReceiptQueries _queries;
    private readonly SerialInstance<Func<Reply>, Reply> _queue;
    private int _pending;

    public RequestDispatcher(ProfileScope root, JournalAccess journalAccess, OperationExecutor executor,
        JournalRecovery recovery, ExecutionObserver observer, int capacity, IArgumentDecoder arguments, ReceiptQueries queries)
    {
        ArgumentNullException.ThrowIfNull(root);
        ArgumentNullException.ThrowIfNull(journalAccess);
        ArgumentNullException.ThrowIfNull(executor);
        ArgumentNullException.ThrowIfNull(recovery);
        ArgumentNullException.ThrowIfNull(observer);
        _journalAccess = journalAccess;
        _executor = executor;
        _recovery = recovery;
        _observer = observer;
        _capacity = capacity;
        ArgumentNullException.ThrowIfNull(arguments);
        _arguments = arguments;
        ArgumentNullException.ThrowIfNull(queries);
        _queries = queries;
        _queue = new(root, journalAccess.Address.Application, journalAccess.Address.Instance, new QueueScheduler(), capacity);
    }

    public async Task<Reply> Invoke(string subject, Request request, CancellationToken cancellation = default)
    {
        var start = Stopwatch.GetTimestamp();
        _observer.Measure("queue.depth", Interlocked.Increment(ref _pending));
        Trace.TraceInformation("Request {0}", request.Id);
        try
        {
            if (request.Arguments is null || request.Arguments.Length > 65536 || string.IsNullOrWhiteSpace(request.Name))
                throw new Rejection(Failure.InvalidInput);
            // The queued delegate has its own stable contract, independent of the operation payload.
            if (request.Schema < 1) throw new Rejection(Failure.InvalidInput);
            var result = await _queue.Execute(_executor.Context(subject, request with { Schema = 1 }, cancellation), () =>
            {
                _observer.Measure("queue.ms", Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                var execution = Stopwatch.GetTimestamp();
                try { return Process(subject, request); }
                finally { _observer.Measure("execution.ms", Stopwatch.GetElapsedTime(execution).TotalMilliseconds); }
            });
            var reply = result is Outcome<Reply>.Success success ? success.Value :
                new Reply(request.Id, 0, Error: ((Outcome<Reply>.Rejected)result).Reason);
            _observer.Measure("rejected", reply.Error == null ? 0 : 1);
            return reply;
        }
        catch (Exception error)
        {
            _observer.Measure("rejected", 1);
            return new(request.Id, 0, Error: OperationExecutor.Error(error));
        }
        finally { Interlocked.Decrement(ref _pending); }
    }

    private T Retry<T>(Func<T> operation)
    {
        for (var attempt = 1; ; attempt++)
        {
            try { return operation(); }
            catch (IOException) when (attempt < 3) { _observer.Measure("storage.retry", 1); }
        }
    }

    private Reply Process(string subject, Request request)
    {
        if (_queries.Find(request.Name) is { } query)
        {
            if (request.Schema != 1) throw new Rejection(Failure.UnknownCommand);
            var receipt = Retry(() => Find(subject, request.Id));
            return receipt.Error == null && !receipt.Pending ? receipt with { Value = query.Project(receipt.Value) } : receipt;
        }
        var operation = _executor.Resolve(request);
        var input = _arguments.Decode(request.Arguments, operation.Input);
        if (input is null || !operation.Input.IsInstanceOfType(input)) throw new Rejection(Failure.InvalidInput);
        if (operation.Query)
        {
            var view = Retry(() => _journalAccess.Store.Transact<(string State, long Version)>(_journalAccess.Address, existing =>
            {
                var current = _journalAccess.Current(existing);
                return ((current.State, current.Version), null);
            }));
            _journalAccess.Demand(subject, Permission.View);
            var state = Wire.Read(view.State, _journalAccess.Application.StateType);
            if (!operation.Allows(state, subject, input)) throw new Rejection(Failure.Forbidden);
            var value = operation.Apply(state, _executor.Context(subject, request), input, view.Version);
            return new(request.Id, view.Version, Wire.Write(value));
        }
        return Retry(() => Submit(subject, request, operation, input));
    }

    private Reply Submit(string subject, Request request, IOperation operation, object input)
    {
        var normalized = request with { Arguments = Wire.Write(input) };
        var hash = Wire.Hash(normalized);
        var receipt = _journalAccess.Store.Transact<Reply?>(_journalAccess.Address, existing =>
        {
            var journal = _journalAccess.Current(existing);
            _journalAccess.Demand(subject, Permission.Execute);
            var state = Wire.Read(journal.State, _journalAccess.Application.StateType);
            var prior = journal.Entries.Find(m => m.Request.Id == request.Id);
            if (prior != null)
            {
                _journalAccess.Demand(subject, Permission.Result);
                if (prior.Subject != subject) throw new Rejection(Failure.Forbidden);
                if (prior.Fingerprint != hash) throw new Rejection(Failure.Conflict);
                return (prior.Result, null);
            }
            if (!operation.Allows(state, subject, input)) throw new Rejection(Failure.Forbidden);
            if (journal.Quarantined || journal.Entries.Count(m => m.Result == null) >= _capacity)
                throw new Rejection(Failure.Overloaded);
            journal.Entries.Add(new(subject, normalized, hash));
            return (null, journal);
        });
        if (receipt != null) return receipt;
        _recovery.Recover();
        return _journalAccess.Store.Transact<Reply>(_journalAccess.Address, current => (current!.Entries.Single(m => m.Request.Id == request.Id).Result ??
            new Reply(request.Id, current.Version, Pending: true), null));
    }

    private Reply Find(string subject, Guid id) => _journalAccess.Store.Transact<Reply>(_journalAccess.Address, journal =>
    {
        _journalAccess.Demand(subject, Permission.Result);
        var entry = journal?.Entries.Find(m => m.Request.Id == id);
        if (entry == null || entry.Subject != subject) throw new Rejection(Failure.Forbidden);
        _journalAccess.Check(journal!);
        _journalAccess.Demand(subject, Permission.Execute);
        return (entry.Result ?? new Reply(id, journal!.Version, Pending: true), null);
    });

    public ValueTask DisposeAsync() => _queue.DisposeAsync();
}
