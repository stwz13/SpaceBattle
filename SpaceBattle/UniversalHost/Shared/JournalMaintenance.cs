using Adapters.Execution;
using Platform.Contracts;
using Platform.Runtime;

internal static class JournalMaintenance
{
    public static IInstanceMaintenance Create(ManagementContext context) =>
        new InstanceMaintenance(
            () => Task.FromResult(context.Snapshots.Capture(context.Instance.Export(context.Subject))),
            context.Codec,
            bytes =>
            {
                context.Instance.Restore(context.Subject, context.Snapshots.Decode(bytes));
                return Task.CompletedTask;
            },
            (request, destination) => Task.FromResult(new TransferReceipt(request, destination, false,
                Wire.Write(context.Instance.Prepare(context.Subject, request, destination)))));
}
