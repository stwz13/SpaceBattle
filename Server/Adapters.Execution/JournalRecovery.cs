using Platform.Contracts;
using System.Diagnostics;

namespace Adapters.Execution;

internal sealed class JournalRecovery
{
    private readonly JournalAccess _journalAccess;
    private readonly OperationExecutor _executor;
    private readonly ExecutionObserver _observer;

    public JournalRecovery(JournalAccess journalAccess, OperationExecutor executor, ExecutionObserver observer)
    {
        ArgumentNullException.ThrowIfNull(journalAccess);
        ArgumentNullException.ThrowIfNull(executor);
        ArgumentNullException.ThrowIfNull(observer);
        _journalAccess = journalAccess;
        _executor = executor;
        _observer = observer;
    }

    public void Recover()
    {
        var start = Stopwatch.GetTimestamp();
        while (_journalAccess.Store.Transact<bool>(_journalAccess.Address, journal =>
        {
            if (journal == null) return (false, null);
            _journalAccess.Check(journal);
            if (journal.Preparing != null || journal.Quarantined) return (false, null);
            var index = journal.Entries.FindIndex(m => m.Result == null);
            if (index < 0) return (false, null);
            var entry = journal.Entries[index];
            var reply = _executor.Apply(journal, entry, false);
            journal.Entries[index] = entry with { Result = reply };
            return (true, journal);
        })) { }
        _observer.Measure("recovery.ms", Stopwatch.GetElapsedTime(start).TotalMilliseconds);
    }

    public void Verify(Journal journal, Journal? prefix = null)
    {
        if (journal.Address != _journalAccess.Address || journal.Package != _journalAccess.Package || journal.Version < 0)
            throw new InvalidDataException();
        JournalInvariants.Validate(journal, _executor.Failures);
        var history = new TransferHistory(journal, prefix);
        var replay = _journalAccess.New();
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
            JournalInvariants.ValidateCommand(item, _executor.Resolve, _journalAccess.Arguments, _executor.Failures);
            if (item.Result == null) { pending = true; continue; }
            if (pending || item.Result.Id != item.Request.Id || item.Result.Pending) throw new InvalidDataException();
            if (item.Result.Error == null && _executor.Apply(replay, item, true) != item.Result) throw new InvalidDataException();
            if (item.Result.Version != replay.Version) throw new InvalidDataException();
            history.Observe(++position, replay.State);
        }
        history.Complete();
        if (journal.Version != replay.Version || journal.State != replay.State) throw new InvalidDataException();
        _journalAccess.Application.Validate(_journalAccess.States.Decode(journal.State));
    }
}
