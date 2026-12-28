namespace Platform.Runtime;

public sealed class HardStopStrategy : IThreadStopStrategy
{
    public void Apply(IThreadStopControl control) => control.StopImmediately();
}
