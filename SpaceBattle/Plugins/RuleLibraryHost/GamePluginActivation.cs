using SpaceBattle.Lib;

namespace SpaceBattle.Http;

internal sealed class GamePluginActivation(IGameRegistry games, Func<string, GamePluginPackage> load)
{
    public async Task Activate(string gameId, string name)
    {
        if (games.Find(gameId) is not IManagedGameHost game)
            throw new InvalidOperationException("The selected game has no managed command queue.");
        var package = load(name);
        await game.Enqueue(() => RegisterIoCDependencyGamePlugins.Activate(package));
    }
}
