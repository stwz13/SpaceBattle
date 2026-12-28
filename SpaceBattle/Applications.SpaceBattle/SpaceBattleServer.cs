using Platform.Contracts;
using Platform.Runtime;
using SpaceBattle.Lib;

namespace Applications.SpaceBattle;

public sealed class SpaceBattleServer(IBattleTransport[] transports, IBattleComposition? composition = null,
    CheckpointScope? scope = null) : IApplicationInstance
{
    private readonly IBattleComposition _composition = composition ?? new LocalBattleComposition();
    private readonly IBattleTransport[] _transports = transports ?? throw new ArgumentNullException(nameof(transports));

    public async Task<IServerSession> StartAsync(IWorkerHost host, string[] arguments)
    {
        var bridge = new SharedWorkerExtension(host);
        var resources = new ResourceGroup();
        try
        {
            var stopping = resources.Own(new CancellationTokenSource());
            var battle = _composition.Prepare(bridge, arguments, resources, stopping.Cancel);
            var app = battle.Application;
            await app.Start();
            resources.Own(new RunningBattle(app));
            var checkpoint = new LiveGameCheckpoint(bridge.Registry, bridge.Lifecycle);
            var access = new BattleAccess(app.Tokens, app.Receiver, battle.Transfer, stopping.Cancel);
            foreach (var transport in battle.Transports.Concat(_transports))
                resources.Own(await transport.OpenAsync(access, arguments));
            return new BattleSession(resources, stopping.Token,
                new BattleMaintenance(checkpoint, bridge.Input, app, battle.Transfer,
                    scope ?? new CheckpointScope("spacebattle", "local", 1)).ForInstance);
        }
        catch
        {
            await resources.DisposeAsync();
            throw;
        }
    }

    private sealed class RunningBattle(IServerApplication application) : IAsyncDisposable
    {
        public ValueTask DisposeAsync() => new(application.Stop());
    }
}
