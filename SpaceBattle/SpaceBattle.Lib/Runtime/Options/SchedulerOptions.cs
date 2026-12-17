namespace SpaceBattle.Lib;

public sealed record SchedulerOptions
{
    public int QuantumMilliseconds { get; set; } = 10;
}
