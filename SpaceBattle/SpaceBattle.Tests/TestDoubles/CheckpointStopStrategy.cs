using SpaceBattle.Lib;

namespace SpaceBattle.Tests;

internal sealed class CheckpointStopStrategy(Action checkpoint) : IThreadStopStrategy
{
    public void Apply(IThreadStopControl control) => control.UpdateBehaviour(() =>
    {
        try { checkpoint(); }
        finally { control.StopImmediately(); }
    });
}
