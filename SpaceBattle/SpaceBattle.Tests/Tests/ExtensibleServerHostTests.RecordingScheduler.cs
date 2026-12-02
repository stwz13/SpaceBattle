using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class ExtensibleServerHostTests
{
    private sealed class RecordingScheduler(IScheduler inner) : IScheduler
    {
        private int _scheduled;
        public int Scheduled => Volatile.Read(ref _scheduled);
        public bool HasCommand() => inner.HasCommand();
        public ICommand Select() => inner.Select();

        public void Add(ICommand command)
        {
            Interlocked.Increment(ref _scheduled);
            inner.Add(command);
        }
    }
}
