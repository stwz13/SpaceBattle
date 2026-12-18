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
        foreach (var item in journal.Entries.Skip(skip))
        {
            if (!ids.Add(item.Request.Id) || item.Fingerprint != Wire.Hash(item.Request)) throw new InvalidDataException();
            if (item.Result == null) { pending = true; continue; }
            if (pending || item.Result.Id != item.Request.Id || item.Result.Pending) throw new InvalidDataException();
            if (item.Result.Error == null && Apply(replay, item, true) != item.Result) throw new InvalidDataException();
            if (item.Result.Version != replay.Version) throw new InvalidDataException();
        }
        if (journal.Version != replay.Version || journal.State != replay.State) throw new InvalidDataException();
        _app.Validate(Wire.Read(journal.State, _app.StateType));
    }

    public void ValidateSnapshot(string subject, Journal snapshot)
    {
        Demand(subject, Permission.Manage);
        Check(snapshot);
        Verify(snapshot);
        if (snapshot.Preparing != null) throw new Rejection(Failure.Conflict);
    }

    public void Restore(string subject, Journal snapshot)
    {
        ValidateSnapshot(subject, snapshot);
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
        if (journal.Preparing != null || journal.Decisions.ContainsKey(id)) throw new Rejection(Failure.Conflict);
        var move = new Move(id, _owner, target, journal.Entries.Count, Wire.Hash(journal.State));
        journal.Preparing = move;
        return (move, journal);
    });

    public void Cancel(string subject, Guid id)
    {
        _store.Transact<bool>(_address, current =>
        {
            Demand(subject, Permission.Transfer);
            if (current?.Preparing?.Id != id) throw new Rejection(Failure.Conflict);
            Check(current);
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
            if (current == null || current.Address != _address || current.Package != _package ||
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
        while (_store.Transact<bool>(_address, current =>
        {
            if (current == null) return (false, null);
            Check(current);
            if (current.Preparing != null || current.Quarantined) return (false, null);
            var index = current.Entries.FindIndex(e => !e.Delivered && e.Result is { Error: null });
            if (index < 0) return (false, null);
            var entry = current.Entries[index];
            sink.Deliver(Wire.Hash(new { _address, entry.Request.Id }), entry.Request.Name, entry.Result!.Version);
            current.Entries[index] = entry with { Delivered = true };
            return (true, current);
        })) { }
        Measure("outbox.ms", Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    public void Resume(string subject, Guid failed)
    {
        _store.Transact<bool>(_address, current =>
        {
            Demand(subject, Permission.Manage);
            if (current == null || !current.Quarantined || current.Entries.Last(e => e.Result != null).Request.Id != failed)
                throw new Rejection(Failure.Conflict);
            Check(current);
            Verify(current);
            current.Quarantined = false;
            return (true, current);
        });
        Recover();
    }
}
