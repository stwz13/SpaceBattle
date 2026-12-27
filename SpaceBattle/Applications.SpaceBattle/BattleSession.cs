using Microsoft.AspNetCore.Builder;
using Platform.Contracts;

namespace Applications.SpaceBattle;

internal sealed class BattleSession(WebApplication app,
    Func<string, IInstanceMaintenance> instance) : IServerSession
{
    public CancellationToken Stopping => app.Lifetime.ApplicationStopping;
    public IInstanceMaintenance ForInstance(string id) => instance(id);
    public async ValueTask DisposeAsync()
    {
        try { await app.StopAsync(); }
        finally { await app.DisposeAsync(); }
    }
}
