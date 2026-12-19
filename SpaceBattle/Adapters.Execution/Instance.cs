using Platform.Contracts;
using Platform.Runtime;
using SpaceBattle.Lib;
using System.Diagnostics;
using System.Text.Json;

namespace Adapters.Execution;

public sealed class ExecutionModule : IApplicationModule
{
    public string Id => "execution";
    public int SdkVersion => 1;
    public void Configure(IModuleRegistration registration)
    {
        registration.Provide<IHandler<Func<Reply>, Reply>, Dispatch>(Lifetime.Call);
        registration.Provide<IReceiptQuery, GetOperation>(Lifetime.Process, multiple: true);
        registration.Provide<ReceiptQueries, ReceiptQueries>(Lifetime.Process);
    }
    public sealed class Dispatch : IHandler<Func<Reply>, Reply>
    {
        public ValueTask<Outcome<Reply>> Execute(CallContext context, Func<Reply> command)
        {
            var reply = command();
            return ValueTask.FromResult<Outcome<Reply>>(new Outcome<Reply>.Success(reply, reply.Version));
        }
    }
}

public sealed partial class Instance : IEndpoint, IAsyncDisposable
{
    private readonly SerialInstance<Func<Reply>, Reply> _queue;
    private readonly IApplication _app;
    private readonly ReceiptQueries _queries;
    private readonly ValidatedState _states;
    private readonly IAccess _access;
    private readonly IJournalStore _store;
    private readonly IMeasurements? _metrics;
    private readonly Address _address;
    private readonly Owner _owner;
    private readonly string _package;
    private readonly int _capacity;
    private readonly TimeSpan _timeout;
    private int _pending;

    public Instance(ProfileScope root, Address address, string package, Owner owner, IJournalStore store,
        IAccess access, bool durable = true, int capacity = 128, IMeasurements? metrics = null, TimeSpan? timeout = null)
    {
        if (durable && !store.Durable) throw new InvalidOperationException("Durable journal required.");
        ArgumentException.ThrowIfNullOrWhiteSpace(address.Tenant);
        ArgumentException.ThrowIfNullOrWhiteSpace(owner.Node);
        ArgumentException.ThrowIfNullOrWhiteSpace(package);
        _app = root.Get<IApplication>();
        _queries = root.Get<ReceiptQueries>();
        _queries.CheckNames(_app.Operations);
        _states = new(_app);
        _address = address;
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(owner.Generation);
        _owner = owner;
        _package = package;
        _access = access;
        _store = store;
        _metrics = metrics;
        _capacity = capacity;
        _timeout = timeout ?? TimeSpan.FromSeconds(30);
        _queue = new(root, address.Application, address.Instance, new QueueScheduler(), capacity);
    }

    private Journal New() => new() { Address = _address, Package = _package, Owner = _owner, State = _states.Encode(_app.Create()) };
    private void Check(Journal journal)
    {
        if (journal.Address != _address || journal.Package != _package || journal.Owner != _owner)
            throw new Rejection(Failure.Conflict);
    }
    private void Demand(string subject, Permission permission)
    {
        if (string.IsNullOrWhiteSpace(subject) || !_access.Allows(subject, permission)) throw new Rejection(Failure.Forbidden);
    }
    private void Measure(string name, double value)
    {
        try { _metrics?.Record(name, value); }
        catch (Exception error) { Trace.TraceError("Observer {0}", error.GetType().Name); }
    }
    private CallContext Context(string subject, Request request, CancellationToken token = default) =>
        new(_address.Application, _address.Instance, request.Id, subject, request.Schema, request.Expected, token);
    private IOperation Resolve(Request request)
    {
        if (request.Schema != 1 || _queries.Find(request.Name) != null || !_app.Operations.TryGetValue(request.Name, out var operation))
            throw new Rejection(Failure.UnknownCommand);
        return operation;
    }
    private static Failure Error(Exception error) => error switch
    {
        Rejection refusal => refusal.Reason,
        JsonException or ArgumentException or OverflowException => Failure.InvalidInput,
        OperationCanceledException => Failure.Canceled,
        _ => Failure.Internal
    };

    public async Task<Reply> Invoke(string subject, Request request, CancellationToken cancellation = default)
    {
        var start = Stopwatch.GetTimestamp();
        Measure("queue.depth", Interlocked.Increment(ref _pending));
        Trace.TraceInformation("Request {0}", request.Id);
        try
        {
            if (request.Arguments is null || request.Arguments.Length > 65536 || string.IsNullOrWhiteSpace(request.Name))
                throw new Rejection(Failure.InvalidInput);
            var result = await _queue.Execute(Context(subject, request, cancellation), () =>
            {
                Measure("queue.ms", Stopwatch.GetElapsedTime(start).TotalMilliseconds);
                var execution = Stopwatch.GetTimestamp();
                try { return Process(subject, request); }
                finally { Measure("execution.ms", Stopwatch.GetElapsedTime(execution).TotalMilliseconds); }
            });
            var reply = result is Outcome<Reply>.Success success ? success.Value :
                new Reply(request.Id, 0, Error: ((Outcome<Reply>.Rejected)result).Reason);
            Measure("rejected", reply.Error == null ? 0 : 1);
            return reply;
        }
        catch (Exception error)
        {
            Measure("rejected", 1);
            return new(request.Id, 0, Error: Error(error));
        }
        finally { Interlocked.Decrement(ref _pending); }
    }

    private T Retry<T>(Func<T> operation)
    {
        foreach (var attempt in Enumerable.Range(1, 3))
        {
            try { return operation(); }
            catch (IOException) when (attempt < 3) { Measure("storage.retry", 1); }
        }
        throw new IOException();
    }

    private Reply Process(string subject, Request request)
    {
        if (_queries.Find(request.Name) is { } query)
        {
            var receipt = Retry(() => Find(subject, request.Id));
            return receipt.Error == null && !receipt.Pending ? receipt with { Value = query.Project(receipt.Value) } : receipt;
        }
        var operation = Resolve(request);
        var input = Wire.Read(request.Arguments, operation.Input);
        if (operation.Query)
        {
            var view = Retry(() => _store.Transact<(string State, long Version)>(_address, existing =>
            {
                var current = Current(existing);
                return ((current.State, current.Version), null);
            }));
            Demand(subject, Permission.View);
            var state = Wire.Read(view.State, _app.StateType);
            if (!operation.Allows(state, subject, input)) throw new Rejection(Failure.Forbidden);
            var value = operation.Apply(state, Context(subject, request), input, view.Version);
            return new(request.Id, view.Version, Wire.Write(value));
        }
        return Retry(() => Submit(subject, request, operation, input));
    }

    private Journal Current(Journal? existing)
    {
        if (existing == null && _owner.Generation != 1) throw new Rejection(Failure.Conflict);
        var journal = existing ?? New();
        Check(journal);
        return journal;
    }

    private Reply Submit(string subject, Request request, IOperation operation, object input)
    {
        var normalized = request with { Arguments = Wire.Write(input) };
        var hash = Wire.Hash(normalized);
        var receipt = _store.Transact<Reply?>(_address, existing =>
        {
            var journal = Current(existing);
            Demand(subject, Permission.Execute);
            var state = Wire.Read(journal.State, _app.StateType);
            var prior = journal.Entries.Find(m => m.Request.Id == request.Id);
            if (prior != null)
            {
                Demand(subject, Permission.Result);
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
        Recover();
        return _store.Transact<Reply>(_address, current => (current!.Entries.Single(m => m.Request.Id == request.Id).Result ??
            new Reply(request.Id, current.Version, Pending: true), null));
    }

    private Reply Find(string subject, Guid id) => _store.Transact<Reply>(_address, journal =>
    {
        Demand(subject, Permission.Result);
        var entry = journal?.Entries.Find(m => m.Request.Id == id);
        if (entry == null || entry.Subject != subject) throw new Rejection(Failure.Forbidden);
        Check(journal!);
        Demand(subject, Permission.Execute);
        return (entry.Result ?? new Reply(id, journal!.Version, Pending: true), null);
    });

    public void Recover()
    {
        var start = Stopwatch.GetTimestamp();
        while (_store.Transact<bool>(_address, journal =>
        {
            if (journal == null) return (false, null);
            Check(journal);
            if (journal.Preparing != null || journal.Quarantined) return (false, null);
            var index = journal.Entries.FindIndex(m => m.Result == null);
            if (index < 0) return (false, null);
            var entry = journal.Entries[index];
            var reply = Apply(journal, entry, false);
            journal.Entries[index] = entry with { Result = reply };
            return (true, journal);
        })) { }
        Measure("recovery.ms", Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    private Reply Apply(Journal journal, Message entry, bool replay)
    {
        var request = entry.Request;
        try
        {
            var operation = Resolve(request);
            var input = Wire.Read(request.Arguments, operation.Input);
            var state = Wire.Read(journal.State, _app.StateType);
            if (!replay) Demand(entry.Subject, Permission.Execute);
            if (operation.Query || !operation.Allows(state, entry.Subject, input)) throw new Rejection(Failure.Forbidden);
            if (request.Expected is long expected && expected != journal.Version) throw new Rejection(Failure.Conflict);
            var version = checked(journal.Version + 1);
            var candidate = ExecutionDeadline.Run(_timeout, token =>
            {
                var context = Context(entry.Subject, request, token);
                var value = Wire.Write(operation.Apply(state, context, input, version));
                token.ThrowIfCancellationRequested();
                return (State: _states.Encode(state), Value: value);
            });
            journal.State = candidate.State;
            journal.Version = version;
            return new(request.Id, version, candidate.Value);
        }
        catch (Exception error)
        {
            var failure = Error(error);
            if (failure is Failure.Internal or Failure.Canceled) journal.Quarantined = true;
            return new(request.Id, journal.Version, Error: failure);
        }
    }
    public ValueTask DisposeAsync() => _queue.DisposeAsync();
}
