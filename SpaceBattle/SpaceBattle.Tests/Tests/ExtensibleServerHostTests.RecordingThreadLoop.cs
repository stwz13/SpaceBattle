using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

public sealed partial class ExtensibleServerHostTests
{
    private sealed class RecordingThreadLoop(IServerThreadLoop inner) : IServerThreadLoop
    {
        private int _steps;
        private int _drains;
        public int Steps => Volatile.Read(ref _steps);
        public int Drains => Volatile.Read(ref _drains);
        public bool IsRunning => inner.IsRunning;
        public void UpdateBehaviour(Action behaviour) => inner.UpdateBehaviour(behaviour);
        public void StopImmediately() => inner.StopImmediately();

        public void Step()
        {
            Interlocked.Increment(ref _steps);
            inner.Step();
        }

        public void SwitchToDrain()
        {
            Interlocked.Increment(ref _drains);
            inner.SwitchToDrain();
        }
    }
}
