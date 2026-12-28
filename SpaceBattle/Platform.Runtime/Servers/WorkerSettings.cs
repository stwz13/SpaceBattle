namespace Platform.Runtime;

public sealed record WorkerSettings(int Threads = 1, int Capacity = 1024, int Replicas = 64, bool PriorityQueues = false)
{
    public WorkerHost Create() => new WorkerHostBuilder(Threads, Capacity, Replicas).WithPriority(PriorityQueues).Build();
}
