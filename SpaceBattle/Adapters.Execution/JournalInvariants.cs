using Platform.Contracts;

namespace Adapters.Execution;

internal static class JournalInvariants
{
    internal static void Validate(Journal journal)
    {
        if (journal.CanceledTransfers is { } canceled &&
            (canceled.Contains(Guid.Empty) || canceled.Overlaps(journal.Decisions.Keys) ||
             journal.Preparing is { } pending && canceled.Contains(pending.Id)))
            throw new InvalidDataException("Conflicting transfer decisions.");

        Reply? last = null;
        foreach (var entry in journal.Entries)
        {
            if (entry.Delivered && entry.Result is not { Pending: false, Error: null })
                throw new InvalidDataException("Delivery requires a successful result.");
            if (entry.Result != null) last = entry.Result;
        }

        if (journal.Quarantined && last?.Error is not (Failure.Internal or Failure.Canceled))
            throw new InvalidDataException("Quarantine requires a failed operation.");
    }
}
