using Platform.Contracts;
using Platform.Runtime;

internal sealed class RebalanceWorkers(IWorkerCapacity capacity) : ISharedCommand
{
    public string Name => "rebalance";

    public async Task<object> Execute(SharedRequest input, IInstanceAccess instances)
    {
        await capacity.Rebalance();
        return new { Rebalanced = true };
    }
}
