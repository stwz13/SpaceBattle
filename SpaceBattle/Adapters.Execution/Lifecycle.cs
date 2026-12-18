using System.Diagnostics;
using Platform.Contracts;

namespace Adapters.Execution;

public sealed partial class Instance
{
    public Journal Export(string subject) => _store.Transact<Journal>(_address, data =>
    {
        Demand(subject, Permission.Export);
        var journal = data ?? throw new Rejection(Failure.InvalidInput);
        Check(journal);
        return (journal, null);
    });

    private void Verify(Journal journal, Journal? prefix = null)
    {
        if (journal.Address != _address || journal.Package != _package || journal.Version < 0)
            throw new InvalidDataException();
        JournalInvariants.Validate(journal);
        var history = new TransferHistory(journal, prefix);
        var replay = New();
        if (prefix != null)
        {
            replay.State = prefix.State;
            replay.Version = prefix.Version;
        }
        var ids = new HashSet<Guid>();
        var pending = false;
        var skip = prefix?.Entries.TakeWhile(item => item.Result != null).Count() ?? 0;
        foreach (var item in journal.Entries.Take(skip)) ids.Add(item.Request.Id);
        var position = skip;
        history.Observe(position, replay.State);
        foreach (var item in journal.Entries.Skip(skip))
        {
            if (!ids.Add(item.Request.Id) || item.Fingerprint != Wire.Hash(item.Request)) throw new InvalidDataException();
            JournalInvariants.ValidateCommand(item, Resolve);
            if (item.Result == null) { pending = true; continue; }
            if (pending || item.Result.Id != item.Request.Id || item.Result.Pending) throw new InvalidDataException();
            if (item.Result.Error == null && Apply(replay, item, true) != item.Result) throw new InvalidDataException();
            if (item.Result.Version != replay.Version) throw new InvalidDataException();
            history.Observe(++position, replay.State);
        }
        history.Complete();
        if (journal.Version != replay.Version || journal.State != replay.State) throw new InvalidDataException();
        _app.Validate(Wire.Read(journal.State, _app.StateType));
    }

    public void ValidateSnapshot(string subject, Journal snapshot)
    {
        Demand(subject, Permission.Manage);
        ValidateOwnedSnapshot(snapshot);
    }

    private void ValidateOwnedSnapshot(Journal snapshot)
    {
        Check(snapshot);
        Verify(snapshot);
        if (snapshot.Preparing != null) throw new Rejection(Failure.Conflict);
    }

    public void Restore(string subject, Journal snapshot)
    {
        Demand(subject, Permission.Manage);
        snapshot = Wire.Read<Journal>(Wire.Write(snapshot));
        ValidateOwnedSnapshot(snapshot);
        _store.Transact<bool>(_address, current =>
        {
            if (current == null) return (true, snapshot);
            Check(current);
            if (current.Preparing != null || snapshot.Entries.Count > current.Entries.Count) throw new Rejection(Failure.Conflict);
            foreach (var (old, live) in snapshot.Entries.Zip(current.Entries))
                if (old.Fingerprint != live.Fingerprint || old.Subject != live.Subject || old.Result != null && old.Result != live.Result)
                    throw new Rejection(Failure.Conflict);
            Verify(current, snapshot);
            return (true, null);
        });
        Recover();
    }

    public Move Prepare(string subject, Guid id, string target) => _store.Transact<Move>(_address, current =>
    {
        Demand(subject, Permission.Transfer);
        var journal = current ?? throw new Rejection(Failure.InvalidInput);
        Check(journal);
        if (id == Guid.Empty || string.IsNullOrWhiteSpace(target) || target == _owner.Node || journal.Quarantined)
            throw new Rejection(Failure.InvalidInput);
        if (journal.Preparing is Move prior && prior.Id == id && prior.Target == target) return (prior, null);
        if (journal.Preparing != null || journal.Decisions.ContainsKey(id) ||
            journal.CanceledTransfers?.Contains(id) == true) throw new Rejection(Failure.Conflict);
        var move = new Move(id, _owner, target, journal.Entries.Count, Wire.Hash(journal.State));
        journal.Preparing = move;
        return (move, journal);
    });

    public void Cancel(string subject, Guid id)
    {
        _store.Transact<bool>(_address, current =>
        {
            Demand(subject, Permission.Transfer);
            if (current == null) throw new Rejection(Failure.Conflict);
            Check(current);
            if (current.CanceledTransfers?.Contains(id) == true) return (true, null);
            if (current.Preparing?.Id != id) throw new Rejection(Failure.Conflict);
            (current.CanceledTransfers ??= []).Add(id);
            current.Preparing = null;
            return (true, current);
        });
        Recover();
    }

    public void ResumeTransfer(string subject, Guid id)
    {
        Demand(subject, Permission.Transfer);
        var move = _store.Transact<Move>(_address, current =>
        {
            if (current == null || current.Package != _package || current.Address != _address)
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
        _store.Transact<bool>(_address, current =>
        {
            Demand(subject, Permission.Transfer);
            if (current == null || current.CanceledTransfers?.Contains(move.Id) == true ||
                current.Address != _address || current.Package != _package ||
                _owner != new Owner(move.Target, checked(move.Source.Generation + 1)))
                throw new Rejection(Failure.Conflict);
            if (current.Decisions.TryGetValue(move.Id, out var decision) && decision == move)
            {
                Check(current);
                return (true, null);
            }
            if (current.Preparing != move || current.Owner != move.Source || move.Position > current.Entries.Count ||
                move.Digest != Wire.Hash(current.State)) throw new Rejection(Failure.Conflict);
            Verify(current);
            current.Decisions.Add(move.Id, move);
            current.Owner = _owner;
            current.Preparing = null;
            return (true, current);
        });
        Recover();
        Measure("transfer.ms", Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    public void Deliver(IEventSink sink)
    {
        var start = Stopwatch.GetTimestamp();
        new EventOutbox(_address, _store, Check).Drain(sink);
        Measure("outbox.ms", Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    public void Resume(string subject, Guid failed)
    {
        _store.Transact<bool>(_address, current =>
        {
            Demand(subject, Permission.Manage);
            if (current == null || !current.Quarantined || current.Entries.LastOrDefault(e => e.Result != null)?.Request.Id != failed)
                throw new Rejection(Failure.Conflict);
            Check(current);
            Verify(current);
            current.Quarantined = false;
            return (true, current);
        });
        Recover();
    }
}
