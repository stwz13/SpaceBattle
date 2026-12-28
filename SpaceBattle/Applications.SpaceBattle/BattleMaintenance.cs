using System.Text;
using Platform.Contracts;
using Platform.Runtime;
using SpaceBattle.Lib;

namespace Applications.SpaceBattle;

internal sealed class BattleMaintenance(LiveGameCheckpoint checkpoint, IGameInputFacade input,
    IServerApplication app, Func<string, string, Task> transfer, CheckpointScope scope)
{
    public IInstanceMaintenance ForInstance(string id) =>
        new InstanceMaintenance(
            async () => Encoding.UTF8.GetBytes(await checkpoint.Capture(id)),
            new InstanceCheckpoint(scope.Application, scope.Tenant, id, scope.Generation),
            bytes => Restore(id, Encoding.UTF8.GetString(bytes)),
            async (request, destination) =>
            {
                await transfer(id, destination);
                return new TransferReceipt(request, destination, true);
            });

    private async Task Restore(string id, string snapshot)
    {
        if (input.ReadSnapshot(snapshot).GameId != id) throw new InvalidDataException("Wrong game in checkpoint.");
        if (app is IGameIdAdmission admission && admission.Denial(id) is { } reason)
            throw new InvalidOperationException(reason);
        var prepared = await app.Runtime.Receive(snapshot);
        try { prepared.Commit([]); }
        catch
        {
            prepared.Abort();
            throw;
        }
    }
}
