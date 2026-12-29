using Platform.Contracts;
using System.Text.Json;

namespace Adapters.Execution;

internal sealed class OperationExecutor
{
    private readonly JournalAccess _journalAccess;
    private readonly TimeSpan _executionTimeout;
    private readonly IOperationDeadline _deadline;

    internal FailurePolicies Failures { get; }
    private readonly OperationCatalog _operations;

    public OperationExecutor(JournalAccess journalAccess, TimeSpan executionTimeout, OperationCatalog operations,
        IEnumerable<IErrorMapper<Failure>> extensions, IOperationDeadline deadline, FailurePolicies failures)
    {
        ArgumentNullException.ThrowIfNull(journalAccess);
        _operations = operations;
        _deadline = deadline;
        Failures = failures;
        _errors = new ErrorChain<Failure>([
            new ErrorMapping<Rejection, Failure>(failure => failure.Reason),
            new ErrorMapping<JsonException, Failure>(_ => Failure.InvalidInput),
            new ErrorMapping<ArgumentException, Failure>(_ => Failure.InvalidInput),
            new ErrorMapping<OverflowException, Failure>(_ => Failure.InvalidInput),
            new ErrorMapping<OperationCanceledException, Failure>(_ => Failure.Canceled),
            .. extensions
        ]);
        _journalAccess = journalAccess;
        _executionTimeout = executionTimeout;
    }

    public CallContext Context(string subject, Request request, CancellationToken token = default) =>
        new(_journalAccess.Address.Application, _journalAccess.Address.Instance, request.Id, subject, request.Schema, request.Expected, token);
    public IOperation Resolve(Request request) => _operations.Resolve(request);
    private readonly IErrorMapper<Failure> _errors;
    public Failure Error(Exception error)
    {
        var failure = _errors.Map(error) ?? Failure.Internal;
        return Failures.Supports(failure) ? failure : Failure.Internal;
    }

    public Reply Apply(Journal journal, Message entry, bool replay)
    {
        var request = entry.Request;
        try
        {
            var operation = Resolve(request);
            var input = _journalAccess.Arguments.Decode(request.Arguments, operation.Input);
            var state = _journalAccess.States.Decode(journal.State);
            if (!replay) _journalAccess.Demand(entry.Subject, Permission.Execute);
            if (operation.Query || !operation.Allows(state, entry.Subject, input)) throw new Rejection(Failure.Forbidden);
            if (request.Expected is long expected && expected != journal.Version) throw new Rejection(Failure.Conflict);
            var version = checked(journal.Version + 1);
            var candidate = _deadline.Run(_executionTimeout, TimeProvider.System, token =>
            {
                var context = Context(entry.Subject, request, token);
                var value = Wire.Write(operation.Apply(state, context, input, version));
                token.ThrowIfCancellationRequested();
                return (State: _journalAccess.States.Encode(state), Value: value);
            });
            journal.State = candidate.State;
            journal.Version = version;
            return new(request.Id, version, candidate.Value);
        }
        catch (Exception error)
        {
            var failure = Error(error);
            if (Failures.RequiresQuarantine(failure, request)) journal.Quarantined = true;
            return new(request.Id, journal.Version, Error: failure);
        }
    }
}
