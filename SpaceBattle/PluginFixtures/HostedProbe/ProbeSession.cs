using Platform.Contracts;

namespace HostedProbe;

internal sealed class ProbeSession(IWorkPool workers, CancellationToken stopping) : IRequestSession, IInstanceMaintenance
{
    public CancellationToken Stopping => stopping;
    public IInstanceMaintenance ForInstance(string id) => this;
    public Task<Reply> Invoke(Request request) =>
        workers.Run("probe", () => new Reply(request.Id, 1, request.Arguments), default);
    public Task SaveAsync(string path) => throw new NotSupportedException();
    public Task<TransferReceipt> TransferAsync(Guid request, string destination) => throw new NotSupportedException();
    public ValueTask DisposeAsync() => ValueTask.CompletedTask;
}
