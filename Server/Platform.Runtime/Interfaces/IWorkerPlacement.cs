namespace Platform.Runtime;

/// <summary>One coordinator per host. Hold session leases only for the duration of a change.</summary>
public interface IWorkerPlacement
{
    void Register(IPlacementSession session, Func<IPlacementLease> acquire);
    int Grow(Func<int> addWorker);
    Task Rebalance();
}
