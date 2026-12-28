using System.Text;
using Platform.Contracts;
using Platform.Runtime;
using SpaceBattle.Lib;

namespace Applications.SpaceBattle;

internal sealed class BattleMaintenance(LiveGameCheckpoint checkpoint, IGameInputFacade input,
    IGameIdAdmission admission, IRemoteServer runtime, Func<string, string, Task> transfer, CheckpointScope scope)
{
    private readonly TransferRequests _requests = new(transfer);

    public IInstanceMaintenance ForInstance(string id) =>
        new InstanceMaintenance(
            async () => Encoding.UTF8.GetBytes(await checkpoint.Capture(id)),
            new InstanceCheckpoint(scope.Application, scope.Tenant, id, scope.Generation),
            bytes => Restore(id, Encoding.UTF8.GetString(bytes)),
            (request, destination) => _requests.Execute(id, request, destination));

    private async Task Restore(string id, string snapshot)
    {
        if (input.ReadSnapshot(snapshot).GameId != id) throw new InvalidDataException("Wrong game in checkpoint.");
        if (admission.Denial(id) is { } reason)
            throw new InvalidOperationException(reason);
        var prepared = await runtime.Receive(snapshot);
        try { prepared.Commit([]); }
        catch
        {
            prepared.Abort();
            throw;
        }
    }
}
