namespace SpaceBattle.Lib;

internal sealed class GameRelocation(
    Func<string, IManagedGame> restore,
    Func<IManagedGame, ICommandTarget?, IManagedGameHost> hostFactory,
    Func<string, ICommandTarget> route, Func<List<IMessage>> buffer, int limit)
{
    public Task RelocateAll(IEnumerable<IManagedGameHost> hosts) =>
        Task.WhenAll(hosts
            .Where(host => host.State == GameHostState.Running)
            .Select(host => (Host: host, Target: route(host.Id)))
            .Where(pair => !ReferenceEquals(pair.Host.Thread, pair.Target))
            .Select(pair => Relocate(pair.Host, pair.Target)));

    private async Task Relocate(IManagedGameHost host, ICommandTarget target)
    {
        try
        {
            var snapshot = await host.BeginTransfer(buffer(), limit).ConfigureAwait(false);
            var game = restore(snapshot);
            game.Paused = true;
            await host.RelocateAsync(hostFactory(game, target)).ConfigureAwait(false);
        }
        catch
        {
            if (host.State == GameHostState.Moving) await host.CancelTransfer().ConfigureAwait(false);
            throw;
        }
    }
}
