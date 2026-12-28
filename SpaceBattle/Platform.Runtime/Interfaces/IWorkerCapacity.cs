namespace Platform.Runtime;

/// <summary>Local operator capability. Never supplied to an application session.</summary>
public interface IWorkerCapacity
{
    int AddWorker();
    Task Rebalance();
    Task<int> RemoveWorker(string id);
}
