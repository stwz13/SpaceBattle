using Platform.Contracts;
using Platform.Runtime;
using SpaceBattle.Lib;

namespace Applications.SpaceBattle;

public sealed class SpaceBattleServer(IBattleTransport transport) : IApplicationInstance
{
    public async Task<IServerSession> StartAsync(IWorkerHost host, string[] arguments)
    {
        var bridge = new SharedWorkerExtension(host);
        var endpoint = await transport.OpenAsync(bridge, bridge, arguments);
        try
        {
            var checkpoint = new LiveGameCheckpoint(bridge.Registry, bridge.Lifecycle);
            return new BattleSession(endpoint, id => new BattleMaintenance(id, checkpoint.Capture, endpoint.Transfer));
        }
        catch
        {
            await endpoint.DisposeAsync();
            throw;
        }
    }
}
