namespace SpaceBattle.Lib;

public sealed class SoftStopStrategy : IThreadStopStrategy
{
    public void Apply(IThreadStopControl control) => control.Drain();
}
