using Platform.Contracts;

namespace Adapters.Execution;

internal sealed class EventOutbox(Address address, IJournalStore store, Action<Journal> requireOwner)
{
    public void Drain(IEventSink sink)
    {
        while (store.Transact<Message?>(address, Next) is Message entry)
        {
            // Keep the original event key across upgrades and owner changes.
            sink.Deliver(Wire.Hash(new { _address = address, entry.Request.Id }), entry.Request.Name, entry.Result!.Version);
            if (!store.Transact<bool>(address, current => Acknowledge(current, entry))) return;
        }
    }

    private (Message?, Journal?) Next(Journal? current)
    {
        if (current == null) return (null, null);
        requireOwner(current);
        if (current.Preparing != null || current.Quarantined) return (null, null);
        return (current.Entries.Find(e => !e.Delivered && e.Result is { Error: null }), null);
    }

    private (bool, Journal?) Acknowledge(Journal? current, Message sent)
    {
        if (current == null) throw new Rejection(Failure.Conflict);
        requireOwner(current);
        if (current.Preparing != null || current.Quarantined) return (false, null);
        var index = current.Entries.FindIndex(e => e.Request.Id == sent.Request.Id);
        if (index < 0 || current.Entries[index] with { Delivered = false } != sent)
            throw new Rejection(Failure.Conflict);
        if (current.Entries[index].Delivered) return (true, null);
        current.Entries[index] = sent with { Delivered = true };
        return (true, current);
    }
}
