namespace Adapters.Execution;

internal sealed class TransferHistory
{
    private readonly Queue<Move> _remaining = new();

    public TransferHistory(Journal journal, Journal? verifiedPrefix)
    {
        if (journal.Preparing is { } pending &&
            (pending.Id == Guid.Empty || pending.Source != journal.Owner || pending.Target == journal.Owner.Node ||
             string.IsNullOrWhiteSpace(pending.Target) || pending.Position < 0 || pending.Position > journal.Entries.Count ||
             pending.Digest != Wire.Hash(journal.State) || journal.Decisions.ContainsKey(pending.Id)))
            throw new InvalidDataException("Invalid prepared transfer.");

        if (verifiedPrefix != null)
        {
            if (journal.Decisions.Count != verifiedPrefix.Decisions.Count ||
                verifiedPrefix.Decisions.Any(p => journal.Decisions.GetValueOrDefault(p.Key) != p.Value))
                throw new InvalidDataException("Transfer history differs from the verified prefix.");
            return;
        }

        if (journal.Owner.Generation != journal.Decisions.Count + 1L || journal.Decisions.Values.Any(m => m == null))
            throw new InvalidDataException("Incomplete transfer history.");

        string? previous = null;
        long position = 0;
        foreach (var (id, move) in journal.Decisions.OrderBy(p => p.Value.Source.Generation))
        {
            if (id == Guid.Empty || id != move.Id || move.Source.Generation != _remaining.Count + 1L ||
                string.IsNullOrWhiteSpace(move.Source.Node) || string.IsNullOrWhiteSpace(move.Target) ||
                move.Target == move.Source.Node || previous != null && previous != move.Source.Node ||
                move.Position < position || move.Position > journal.Entries.Count)
                throw new InvalidDataException("Invalid transfer chain.");
            previous = move.Target;
            position = move.Position;
            _remaining.Enqueue(move);
        }
        if (previous != null && previous != journal.Owner.Node || journal.Preparing?.Position < position)
            throw new InvalidDataException("Transfer history ends at a different owner.");
    }

    public void Observe(int position, string state)
    {
        // Position counts accepted requests, including commands still pending at preparation.
        if (_remaining.Count == 0) return;
        var digest = Wire.Hash(state);
        while (_remaining.TryPeek(out var move))
        {
            if (move.Digest == digest) _remaining.Dequeue();
            else if (position >= move.Position) throw new InvalidDataException("Unreachable transfer state.");
            else break;
        }
    }

    public void Complete()
    {
        if (_remaining.Count != 0) throw new InvalidDataException("Unverified transfer state.");
    }
}
