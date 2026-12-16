namespace SpaceBattle.Http;

internal sealed class LobbyRoutes : IHttpRouteModule
{
    public void Map(WebApplication app) => GameRuleEndpoints.Map(app);
}
