public sealed record SharedProfile(Dictionary<string, string> Applications, string? Hosted = null,
    int Threads = 1, int Capacity = 1024, int Replicas = 64)
{
    public CancellationToken ShutdownToken(CancellationToken primary) =>
        Transports.Count + Applications.Count == 0 ? primary : default;

    public Dictionary<string, TransportProfile> Transports { get; init; } = [];
}
