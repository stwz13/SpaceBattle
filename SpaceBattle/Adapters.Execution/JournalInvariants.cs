using Platform.Contracts;

namespace Adapters.Execution;

internal static class JournalInvariants
{
    internal static void RequireStableOwner(Journal snapshot)
    {
        if (snapshot.Preparing != null) throw new Rejection(Failure.Conflict);
    }

    internal static void ValidateCommand(Message entry, Func<Request, IOperation> resolve, IStoredArgumentCodec arguments, FailurePolicies failures)
    {
        var request = entry.Request;
        if (request.Id == Guid.Empty || request.Expected < 0 || string.IsNullOrWhiteSpace(entry.Subject) ||
            string.IsNullOrWhiteSpace(request.Name) ||
            entry.Result is { Error: { } error } && (!failures.Supports(error) || entry.Result.Value != null))
            throw new InvalidDataException("Invalid journal entry.");
        try
        {
            var operation = resolve(request);
            if (operation.Query) throw new InvalidDataException("Queries cannot be journaled.");
            _ = arguments.Decode(request.Arguments, operation.Input);
        }
        catch (Exception ex) when (ex is Rejection or System.Text.Json.JsonException or ArgumentException)
        {
            throw new InvalidDataException("Invalid recorded command.", ex);
        }
    }

    internal static void Validate(Journal journal, FailurePolicies failures)
    {
        if (journal.CanceledTransfers is { } canceled &&
            (canceled.Contains(Guid.Empty) || canceled.Overlaps(journal.Decisions.Keys) ||
             journal.Preparing is { } pending && canceled.Contains(pending.Id)))
            throw new InvalidDataException("Conflicting transfer decisions.");

        Message? last = null;
        foreach (var entry in journal.Entries)
        {
            if (entry == null || entry.Request == null) throw new InvalidDataException("Missing entry.");
            if (entry.Delivered && entry.Result is not { Pending: false, Error: null })
                throw new InvalidDataException("Delivery requires a successful result.");
            if (entry.Result != null) last = entry;
        }

        if (journal.Quarantined && (last?.Result!.Error is not { } reason || !failures.RequiresQuarantine(reason, last.Request)))
            throw new InvalidDataException("Quarantine requires a failed operation.");
    }
}
