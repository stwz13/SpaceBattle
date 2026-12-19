using Platform.Contracts;
using System.Text.Json;

namespace Adapters.Execution;

internal sealed class OperationExecutor
{
    private readonly JournalAccess _journalAccess;
    private readonly TimeSpan _executionTimeout;

    public OperationExecutor(JournalAccess journalAccess, TimeSpan executionTimeout)
    {
        ArgumentNullException.ThrowIfNull(journalAccess);
        _journalAccess = journalAccess;
        _executionTimeout = executionTimeout;
    }

    public CallContext Context(string subject, Request request, CancellationToken token = default) =>
        new(_journalAccess.Address.Application, _journalAccess.Address.Instance, request.Id, subject, request.Schema, request.Expected, token);
    public IOperation Resolve(Request request)
    {
        if (request.Schema != 1 || !_journalAccess.Application.Operations.TryGetValue(request.Name, out var operation))
            throw new Rejection(Failure.UnknownCommand);
        return operation;
    }
    public static Failure Error(Exception error) => error switch
    {
        Rejection refusal => refusal.Reason,
        JsonException or ArgumentException or OverflowException => Failure.InvalidInput,
        OperationCanceledException => Failure.Canceled,
        _ => Failure.Internal
    };

    public Reply Apply(Journal journal, Message entry, bool replay)
    {
        var request = entry.Request;
        try
        {
            var operation = Resolve(request);
            var input = Wire.Read(request.Arguments, operation.Input);
            var state = Wire.Read(journal.State, _journalAccess.Application.StateType);
            if (!replay) _journalAccess.Demand(entry.Subject, Permission.Execute);
            if (operation.Query || !operation.Allows(state, entry.Subject, input)) throw new Rejection(Failure.Forbidden);
            if (request.Expected is long expected && expected != journal.Version) throw new Rejection(Failure.Conflict);
            using var timeout = new CancellationTokenSource(_executionTimeout);
            if (_executionTimeout == TimeSpan.Zero) timeout.Cancel();
            var version = checked(journal.Version + 1);
            var context = Context(entry.Subject, request, timeout.Token);
            var work = Task.Run(() => operation.Apply(state, context, input, version), timeout.Token);
            var value = Wire.Write(work.WaitAsync(timeout.Token).GetAwaiter().GetResult());
            timeout.Token.ThrowIfCancellationRequested();
            journal.State = _journalAccess.States.Encode(state);
            journal.Version = version;
            return new(request.Id, version, value);
        }
        catch (Exception error)
        {
            var failure = Error(error);
            if (failure is Failure.Internal or Failure.Canceled) journal.Quarantined = true;
            return new(request.Id, journal.Version, Error: failure);
        }
    }
}
