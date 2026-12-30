public sealed record SharedProfile(Dictionary<string, string> Applications, string? Hosted = null,
    int Threads = 1, int Capacity = 1024, int Replicas = 64, bool PriorityQueues = false)
{
    public CancellationToken ShutdownToken(CancellationToken primary) =>
        HostedInstances.Count + Applications.Count == 0 ? primary : default;

    public Dictionary<string, HostedInstanceProfile> HostedInstances { get; init; } = [];
    public Dictionary<string, TransportProfile> Transports { get; init; } = [];
}
