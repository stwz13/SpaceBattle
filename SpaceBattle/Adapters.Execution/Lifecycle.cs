using Platform.Contracts;
using System.Diagnostics;

namespace Adapters.Execution;

internal sealed class InstanceLifecycle
{
    private readonly JournalAccess _journalAccess;
    private readonly JournalRecovery _recovery;
    private readonly ExecutionObserver _observer;

    public InstanceLifecycle(JournalAccess journalAccess, JournalRecovery recovery, ExecutionObserver observer)
    {
        ArgumentNullException.ThrowIfNull(journalAccess);
        ArgumentNullException.ThrowIfNull(recovery);
        ArgumentNullException.ThrowIfNull(observer);
        _journalAccess = journalAccess;
        _recovery = recovery;
        _observer = observer;
    }

    public Journal Export(string subject) => _journalAccess.Store.Transact<Journal>(_journalAccess.Address, data =>
    {
        _journalAccess.Demand(subject, Permission.Export);
        var journal = data ?? throw new Rejection(Failure.InvalidInput);
        _journalAccess.Check(journal);
        return (journal, null);
    });

    public void ValidateSnapshot(string subject, Journal snapshot)
    {
        _journalAccess.Demand(subject, Permission.Manage);
        ValidateOwnedSnapshot(snapshot);
    }

    private void ValidateOwnedSnapshot(Journal snapshot)
    {
        _journalAccess.Check(snapshot);
        _recovery.Verify(snapshot);
        if (snapshot.Preparing != null) throw new Rejection(Failure.Conflict);
    }

    public void Restore(string subject, Journal snapshot)
    {
        _journalAccess.Demand(subject, Permission.Manage);
        snapshot = Wire.Read<Journal>(Wire.Write(snapshot));
        ValidateOwnedSnapshot(snapshot);
        _journalAccess.Store.Transact<bool>(_journalAccess.Address, current =>
        {
            if (current == null) return (true, snapshot);
            _journalAccess.Check(current);
            if (current.Preparing != null || snapshot.Entries.Count > current.Entries.Count) throw new Rejection(Failure.Conflict);
            foreach (var (old, live) in snapshot.Entries.Zip(current.Entries))
                if (old.Fingerprint != live.Fingerprint || old.Subject != live.Subject || old.Result != null && old.Result != live.Result)
                    throw new Rejection(Failure.Conflict);
            _recovery.Verify(current, snapshot);
            return (true, null);
        });
        _recovery.Recover();
    }

    public Move Prepare(string subject, Guid id, string target) => _journalAccess.Store.Transact<Move>(_journalAccess.Address, current =>
    {
        _journalAccess.Demand(subject, Permission.Transfer);
        var journal = current ?? throw new Rejection(Failure.InvalidInput);
        _journalAccess.Check(journal);
        if (id == Guid.Empty || string.IsNullOrWhiteSpace(target) || target == _journalAccess.Owner.Node || journal.Quarantined)
            throw new Rejection(Failure.InvalidInput);
        if (journal.Preparing is Move prior && prior.Id == id && prior.Target == target) return (prior, null);
        if (journal.Preparing != null || journal.Decisions.ContainsKey(id) ||
            journal.CanceledTransfers?.Contains(id) == true) throw new Rejection(Failure.Conflict);
        var move = new Move(id, _journalAccess.Owner, target, journal.Entries.Count, Wire.Hash(journal.State));
        journal.Preparing = move;
        return (move, journal);
    });

    public void Cancel(string subject, Guid id)
    {
        _journalAccess.Store.Transact<bool>(_journalAccess.Address, current =>
        {
            _journalAccess.Demand(subject, Permission.Transfer);
            if (current == null) throw new Rejection(Failure.Conflict);
            _journalAccess.Check(current);
            if (current.CanceledTransfers?.Contains(id) == true) return (true, null);
            if (current.Preparing?.Id != id) throw new Rejection(Failure.Conflict);
            (current.CanceledTransfers ??= []).Add(id);
            current.Preparing = null;
            return (true, current);
        });
        _recovery.Recover();
    }

    public void ResumeTransfer(string subject, Guid id)
    {
        _journalAccess.Demand(subject, Permission.Transfer);
        var move = _journalAccess.Store.Transact<Move>(_journalAccess.Address, current =>
        {
            if (current == null || current.Package != _journalAccess.Package || current.Address != _journalAccess.Address)
                throw new Rejection(Failure.Conflict);
            var decision = current.Decisions.GetValueOrDefault(id) ?? current.Preparing;
            if (decision == null || decision.Id != id) throw new Rejection(Failure.Conflict);
            return (decision, null);
        });
        TakeOver(subject, move);
    }

    public void TakeOver(string subject, Move move)
    {
        var start = Stopwatch.GetTimestamp();
        _journalAccess.Store.Transact<bool>(_journalAccess.Address, current =>
        {
            _journalAccess.Demand(subject, Permission.Transfer);
            if (current == null || current.CanceledTransfers?.Contains(move.Id) == true ||
                current.Address != _journalAccess.Address || current.Package != _journalAccess.Package ||
                _journalAccess.Owner != new Owner(move.Target, checked(move.Source.Generation + 1)))
                throw new Rejection(Failure.Conflict);
            if (current.Decisions.TryGetValue(move.Id, out var decision) && decision == move)
            {
                _journalAccess.Check(current);
                return (true, null);
            }
            if (current.Preparing != move || current.Owner != move.Source || move.Position > current.Entries.Count ||
                move.Digest != Wire.Hash(current.State)) throw new Rejection(Failure.Conflict);
            _recovery.Verify(current);
            current.Decisions.Add(move.Id, move);
            current.Owner = _journalAccess.Owner;
            current.Preparing = null;
            return (true, current);
        });
        _recovery.Recover();
        _observer.Measure("transfer.ms", Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    public void Deliver(IEventSink sink)
    {
        var start = Stopwatch.GetTimestamp();
        new EventOutbox(_journalAccess.Address, _journalAccess.Store, _journalAccess.Check).Drain(sink);
        _observer.Measure("outbox.ms", Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    public void Resume(string subject, Guid failed)
    {
        _journalAccess.Store.Transact<bool>(_journalAccess.Address, current =>
        {
            _journalAccess.Demand(subject, Permission.Manage);
            if (current == null || !current.Quarantined || current.Entries.LastOrDefault(e => e.Result != null)?.Request.Id != failed)
                throw new Rejection(Failure.Conflict);
            _journalAccess.Check(current);
            _recovery.Verify(current);
            current.Quarantined = false;
            return (true, current);
        });
        _recovery.Recover();
    }
    public bool CanEvict() => _journalAccess.Store.Transact<bool>(_journalAccess.Address, data =>
        (data?.Preparing == null && data?.Entries.Any(m => m.Result == null) != true, null));
}
