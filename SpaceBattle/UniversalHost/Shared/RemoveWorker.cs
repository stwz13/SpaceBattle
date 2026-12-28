using Platform.Contracts;
using Platform.Runtime;

internal sealed class RemoveWorker(IWorkerCapacity capacity) : ISharedCommand
{
    public string Name => "remove-worker";

    public async Task<object> Execute(SharedRequest input, IInstanceAccess instances) =>
        new { Threads = await capacity.RemoveWorker(input.Target) };
}
