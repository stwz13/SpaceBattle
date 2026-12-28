using Platform.Contracts;
using Platform.Runtime;

namespace Applications.SpaceBattle;

internal sealed class BattleSession(ResourceGroup resources, CancellationToken stopping,
    Func<string, IInstanceMaintenance> instance) : IServerSession
{
    public CancellationToken Stopping => stopping;
    public IInstanceMaintenance ForInstance(string id) => instance(id);
    public ValueTask DisposeAsync() => resources.DisposeAsync();
}
