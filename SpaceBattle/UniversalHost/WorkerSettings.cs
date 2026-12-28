using Platform.Runtime;

public sealed record WorkerSettings(int Threads = 1, int Capacity = 1024, int Replicas = 64)
{
    public WorkerHost Create() => new WorkerHostBuilder(Threads, Capacity, Replicas).Build();
}
