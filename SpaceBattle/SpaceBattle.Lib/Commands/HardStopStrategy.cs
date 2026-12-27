namespace SpaceBattle.Lib;

public sealed class HardStopStrategy : IThreadStopStrategy
{
    public void Apply(IThreadStopControl control) => control.StopImmediately();
}
