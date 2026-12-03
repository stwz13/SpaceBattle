using System.Diagnostics;

namespace SpaceBattle.Lib;

public readonly record struct WorkerActivity(long Timestamp, long BusyTicks, long InboxCommands,
    long ScheduledCommands, long Rejected);

public sealed class WorkerMeasurements
{
    private readonly object _gate = new();
    private long _started;
    private long _busyTicks;
    private long _inbox;
    private long _scheduled;
    private long _rejected;

    internal void Receive(ICommandReceiver receiver, ICommand command, bool scheduled)
    {
        lock (_gate) _started = Stopwatch.GetTimestamp();
        try { receiver.Receive(command); }
        finally { Complete(scheduled); }
    }

    private void Complete(bool scheduled)
    {
        lock (_gate)
        {
            _busyTicks += Stopwatch.GetTimestamp() - _started;
            _started = 0;
            if (scheduled) _scheduled++;
            else _inbox++;
        }
    }

    internal bool TryAdd(ICommandProducer inbox, ICommand command)
    {
        if (inbox.TryAdd(command)) return true;
        Interlocked.Increment(ref _rejected);
        return false;
    }

    public WorkerActivity Read()
    {
        lock (_gate)
        {
            var now = Stopwatch.GetTimestamp();
            var busy = _busyTicks + (_started == 0 ? 0 : now - _started);
            return new(now, busy, _inbox, _scheduled, Interlocked.Read(ref _rejected));
        }
    }
}
