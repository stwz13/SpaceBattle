using System.Diagnostics;

namespace SpaceBattle.Lib;

public readonly record struct GameActivity(long Quanta, long Commands, long ElapsedTicks, long Overruns,
    long TimedMessages, long WaitTicks, int Pending);

public sealed class GameMeasurements
{
    private readonly object _gate = new();
    private readonly double _budgetTicks;
    private readonly GameMeasurements? _aggregate;
    private GameActivity _activity;
    private int _pending;

    public GameMeasurements() { }

    internal GameMeasurements(int quantumMilliseconds, GameMeasurements aggregate)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(quantumMilliseconds);
        _aggregate = aggregate ?? throw new ArgumentNullException(nameof(aggregate));
        _budgetTicks = quantumMilliseconds * (Stopwatch.Frequency / 1000d);
    }

    internal void Enqueued() => Interlocked.Increment(ref _pending);
    internal void Dequeued() => Interlocked.Decrement(ref _pending);

    internal void Execute(IEnumerable<ICommand> pending)
    {
        var start = Stopwatch.GetTimestamp();
        var commands = 0;
        var messages = 0;
        var waitTicks = 0L;
        try
        {
            foreach (var command in pending)
            {
                commands++;
                if (command is InterpretMessageCommand { ReceivedAt: > 0 } message)
                {
                    messages++;
                    waitTicks += Stopwatch.GetTimestamp() - message.ReceivedAt;
                }
                command.Execute();
            }
        }
        finally
        {
            Complete(commands, Stopwatch.GetTimestamp() - start, messages, waitTicks);
        }
    }

    private void Complete(int commands, long elapsedTicks, int messages, long waitTicks)
    {
        if (commands == 0) return;
        var overrun = _budgetTicks > 0 && elapsedTicks > _budgetTicks;
        Record(commands, elapsedTicks, overrun, messages, waitTicks);
        _aggregate?.Record(commands, elapsedTicks, overrun, messages, waitTicks);
    }

    private void Record(int commands, long elapsedTicks, bool overrun, int messages, long waitTicks)
    {
        lock (_gate)
            _activity = new(_activity.Quanta + 1, _activity.Commands + commands, _activity.ElapsedTicks + elapsedTicks,
                _activity.Overruns + (overrun ? 1 : 0), _activity.TimedMessages + messages, _activity.WaitTicks + waitTicks, 0);
    }

    public GameActivity Read()
    {
        lock (_gate) return _activity with { Pending = Volatile.Read(ref _pending) };
    }
}
