using Microsoft.Extensions.DependencyInjection;
using Platform.Contracts;
using Platform.Runtime;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace Applications.SpaceBattle;

public sealed class SharedBattleServer : IApplicationInstance
{
    public async Task<IServerSession> StartAsync(IWorkerHost host, string[] arguments)
    {
        var bridge = new SharedWorkerExtension(host);
        var app = Program.Build(["--applicationName", typeof(Program).Assembly.GetName().Name!, .. arguments],
            services => services.AddSingleton<IServerExtension>(bridge));
        try
        {
            await app.StartAsync();
            var transfer = app.Services.GetRequiredService<HttpGameServices>().Transfer;
            var checkpoint = new LiveGameCheckpoint(bridge.Registry, bridge.Lifecycle);
            return new BattleSession(app,
                id => new BattleMaintenance(id, checkpoint.Capture, transfer));
        }
        catch
        {
            await app.DisposeAsync();
            throw;
        }
    }
}
