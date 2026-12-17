namespace SpaceBattle.Lib;

public sealed class QueueOptions
{
    public int InboxCapacity { get; set; } = 1024;
    public bool PriorityQueues { get; set; } = true;
}
