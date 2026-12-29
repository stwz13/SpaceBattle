using Platform.Contracts;
using Platform.Runtime;

internal sealed class AddWorker(IWorkerCapacity capacity) : ISharedCommand
{
    public string Name => "add-worker";

    public Task<object> Execute(SharedRequest input, IInstanceAccess instances) =>
        Task.FromResult<object>(new { Threads = capacity.AddWorker() });
}
