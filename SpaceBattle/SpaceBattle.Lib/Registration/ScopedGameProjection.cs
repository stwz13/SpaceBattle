using System.Text.Json.Nodes;

namespace SpaceBattle.Lib;

public static class ScopedGameProjection
{
    public static bool TryRead(GamePluginService<Func<PlayerIdentity, JsonObject?>> projection, PlayerIdentity player,
        out JsonObject? document)
    {
        document = null;
        if (!ScopeExecution.TryResolve<Func<PlayerIdentity, JsonObject?>>(projection.Key, out var read)) return false;
        document = read(player)?.DeepClone().AsObject();
        return true;
    }
}
