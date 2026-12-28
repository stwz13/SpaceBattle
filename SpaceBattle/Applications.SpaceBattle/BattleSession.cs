using SpaceBattle.Lib;
using Platform.Contracts;

namespace Applications.SpaceBattle;

internal sealed class BattleSession(IBattleEndpoint endpoint,
    Func<string, IInstanceMaintenance> instance) : IServerSession
{
    public CancellationToken Stopping => endpoint.Stopping;
    public IInstanceMaintenance ForInstance(string id) => instance(id);
    public ValueTask DisposeAsync() => endpoint.DisposeAsync();
}
