using Microsoft.Extensions.DependencyInjection;
using Platform.Contracts;
using Platform.Runtime;
using SpaceBattle.Http;
using SpaceBattle.Lib;

namespace Applications.SpaceBattle;

public sealed class SpaceBattleServer : IHostedApplication, IApplicationInstance
{
    private static string[] HostArguments(string[] arguments) =>
        ["--applicationName", typeof(Program).Assembly.GetName().Name!, .. arguments];

    public void Run(string[] arguments) => Program.Main(HostArguments(arguments));

    public async Task<IServerSession> StartAsync(IWorkerHost host, string[] arguments)
    {
        var bridge = new SharedWorkerExtension(host);
        var app = Program.Build(HostArguments(arguments),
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
