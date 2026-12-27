using Adapters.Execution;
using Platform.Contracts;

public sealed class JournalMaintenance(ManagementContext context) : IInstanceMaintenance
{
    public Task SaveAsync(string path)
    {
        context.Snapshots.Save(path, context.Instance.Export(context.Subject), context.Codec, createOnly: true);
        return Task.CompletedTask;
    }

    public Task<TransferReceipt> TransferAsync(Guid request, string destination) =>
        Task.FromResult(new TransferReceipt(request, destination, false,
            Wire.Write(context.Instance.Prepare(context.Subject, request, destination))));
}
