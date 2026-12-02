namespace SpaceBattle.Lib;

public interface IGameStarter
{
    IManagedGameHost StartCore(IManagedGame game);

    async Task<IManagedGameHost> StartCoreAsync(IManagedGame game)
    {
        var host = StartCore(game);
        await host.Execute(() => { }).ConfigureAwait(false);
        return host;
    }
}
