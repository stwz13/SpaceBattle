namespace Platform.Tests;

internal sealed class TestPlacement : IPlacementLease
{
    public Task Rebalance() => Task.CompletedTask;
    public void Dispose() { }
}
