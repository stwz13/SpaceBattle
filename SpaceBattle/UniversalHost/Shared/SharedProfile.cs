public sealed record SharedProfile(Dictionary<string, string> Applications, string? Hosted = null,
    int Threads = 1, int Capacity = 1024, int Replicas = 64);
