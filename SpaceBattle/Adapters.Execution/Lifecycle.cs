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

    private static void RequireIntegrity(bool valid)
    {
        if (!valid) throw new InvalidDataException();
    }

    private void Verify(Journal journal, Journal? prefix = null)
    {
        RequireIntegrity(journal.Version >= 0);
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
            RequireIntegrity(ids.Add(item.Request.Id));
            RequireIntegrity(item.Fingerprint == Wire.Hash(item.Request));
            if (item.Result is not { } result)
            {
                pending = true;
                continue;
            }
            RequireIntegrity(!pending && result.Id == item.Request.Id && !result.Pending);
            RequireIntegrity(result.Error != null || Apply(replay, item, true) == result);
            RequireIntegrity(result.Version == replay.Version);
        }
        RequireIntegrity(journal.Version == replay.Version && journal.State == replay.State);
        _app.Validate(Wire.Read(journal.State, _app.StateType));
    }

    public void ValidateSnapshot(string subject, Journal snapshot)
    {
        Demand(subject, Permission.Manage);
        Check(snapshot);
        Verify(snapshot);
        RequireMatch(snapshot.Preparing == null);
    }

    public void Restore(string subject, Journal snapshot)
    {
        ValidateSnapshot(subject, snapshot);
        _store.Transact<bool>(_address, current =>
        {
            if (current == null) return (true, snapshot);
            Check(current);
            RequireMatch(current.Preparing == null && snapshot.Entries.Count <= current.Entries.Count);
            foreach (var (old, live) in snapshot.Entries.Zip(current.Entries))
            {
                RequireMatch(old.Fingerprint == live.Fingerprint);
                RequireMatch(old.Subject == live.Subject);
                RequireMatch(old.Result == null || old.Result == live.Result);
            }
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
        RequireMatch(journal.Preparing == null && !journal.Decisions.ContainsKey(id));
        var move = new Move(id, _owner, target, journal.Entries.Count, Wire.Hash(journal.State));
        journal.Preparing = move;
        return (move, journal);
    });

    public void Cancel(string subject, Guid id)
    {
        _store.Transact<bool>(_address, current =>
        {
            Demand(subject, Permission.Transfer);
            RequireMatch(current?.Preparing?.Id == id);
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
            var journal = CheckIdentity(current);
            var decision = journal.Decisions.GetValueOrDefault(id) ?? journal.Preparing;
            RequireMatch(decision != null && decision.Id == id);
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
            var journal = CheckIdentity(current);
            RequireMatch(_owner == new Owner(move.Target, checked(move.Source.Generation + 1)));
            if (journal.Decisions.TryGetValue(move.Id, out var decision) && decision == move)
            {
                Check(journal);
                return (true, null);
            }
            RequireMatch(journal.Preparing == move && journal.Owner == move.Source);
            RequireMatch(move.Position <= journal.Entries.Count && move.Digest == Wire.Hash(journal.State));
            Verify(journal);
            journal.Decisions.Add(move.Id, move);
            journal.Owner = _owner;
            journal.Preparing = null;
            return (true, journal);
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
