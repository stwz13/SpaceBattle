namespace Platform.Runtime;

/// <summary>Holds the application's placement stable for one host operation.</summary>
public interface IPlacementLease : IDisposable
{
    Task Rebalance();
}
